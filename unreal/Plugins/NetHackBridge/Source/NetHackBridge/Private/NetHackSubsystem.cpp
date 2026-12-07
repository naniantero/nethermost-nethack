// UNTESTED: written without an Unreal install. The C side is proven by host/nh_host.c.
#include "NetHackSubsystem.h"
#include "HAL/PlatformProcess.h"
#include "HAL/RunnableThread.h"
#include "Misc/Paths.h"
#include "nhbridge.h"
#include <cstdarg>
#include <cstring>
#include <unistd.h>
#include <stdlib.h>

extern "C" {
int nhmain(int argc, char* argv[]);
typedef void (*shim_callback_t)(const char* name, void* ret_ptr, const char* fmt, ...);
void shim_graphics_set_callback(shim_callback_t cb);
}

namespace { UNetHackSubsystem* GSub = nullptr; int GWinType[64]; int GNextWin = 1; }

struct FGlyphPrefix { int Glyph; int TtyChar; uint32 FrameColor; }; // prefix of glyph_info

// Same protocol as host/nh_host.c: fmt[0] = return type, rest = args (ints promoted, s/p pointers).
static void NHCallback(const char* Name, void* Ret, const char* Fmt, ...)
{
	va_list Ap; int Iv[8] = {0}; void* Pv[8] = {nullptr}; int Ni = 0, Np = 0;
	va_start(Ap, Fmt);
	for (const char* F = Fmt + 1; *F; ++F)
	{
		if (*F == 's' || *F == 'p') Pv[Np++ & 7] = va_arg(Ap, void*);
		else if (*F != 'v') Iv[Ni++ & 7] = va_arg(Ap, int);
	}
	va_end(Ap);
	UNetHackSubsystem* S = GSub;
	if (!S) return;

	if (!strcmp(Name, "shim_create_nhwindow")) { int Id = GNextWin++; if (Id < 64) GWinType[Id] = Iv[0]; *(int*)Ret = Id; }
	else if (!strcmp(Name, "shim_clear_nhwindow")) { if (Iv[0] >= 0 && Iv[0] < 64 && GWinType[Iv[0]] == 3) S->Internal_ClearMap(); }
	else if (!strcmp(Name, "shim_print_glyph"))
	{
		const FGlyphPrefix* G = (const FGlyphPrefix*)Pv[0];
		if (Iv[0] >= 0 && Iv[0] < 64 && GWinType[Iv[0]] == 3 && G)
			S->Internal_SetGlyph(Iv[1], Iv[2], (G->TtyChar >= 32 && G->TtyChar < 127) ? G->TtyChar : '?');
	}
	else if (!strcmp(Name, "shim_raw_print") || !strcmp(Name, "shim_putstr"))
		S->Internal_AddMessage(UTF8_TO_TCHAR((const char*)Pv[0]));
	else if (!strcmp(Name, "shim_display_nhwindow")) S->Internal_Publish();
	else if (!strcmp(Name, "shim_nh_poskey") || !strcmp(Name, "shim_nhgetch"))
	{
		S->Internal_Publish();
		*(int*)Ret = S->Internal_WaitForKey();
		if (Pv[0]) *(int16*)Pv[0] = 0;
		if (Pv[1]) *(int16*)Pv[1] = 0;
		if (Pv[2]) *(int*)Pv[2] = 0;
	}
	else if (!strcmp(Name, "shim_yn_function")) { const char* Q = (const char*)Pv[0]; *(char*)Ret = (Q && strstr(Q, "Really quit")) ? 'y' : (Iv[0] ? (char)Iv[0] : 'y'); }
	else if (!strcmp(Name, "shim_select_menu")) { *(int*)Ret = 0; if (Pv[0]) *(void**)Pv[0] = nullptr; }
	else if (!strcmp(Name, "shim_player_selection_or_tty")) *(unsigned char*)Ret = 1;
	else if (!strcmp(Name, "shim_getlin")) { char* B = (char*)Pv[1]; if (B) { B[0] = '\033'; B[1] = 0; } }
	else if (!strcmp(Name, "shim_get_color_string")) *(const char**)Ret = "";
	else if (!strcmp(Name, "shim_getmsghistory")) *(char**)Ret = nullptr;
	else if (Ret && Fmt[0] != 'v') memset(Ret, 0, Fmt[0] == 'c' || Fmt[0] == 'b' ? 1 : Fmt[0] == '2' ? 2 : sizeof(void*));
}

class FNetHackThread : public FRunnable
{
public:
	virtual uint32 Run() override
	{
		const char* Dir = NETHACK_RUNTIME_DIR;
		setenv("HACKDIR", Dir, 1); setenv("NETHACKDIR", Dir, 1);
		setenv("NETHACKOPTIONS", "role:Valkyrie,race:human,gender:female,align:neutral,!autopickup,!tutorial,!legacy,!news,!mail", 1);
		if (chdir(Dir) != 0) return 1;
		shim_graphics_set_callback(NHCallback);
		char Arg0[] = "nethack", Arg1[] = "-u", Arg2[] = "Hero";
		char* Argv[] = { Arg0, Arg1, Arg2, nullptr };
		nhmain(3, Argv); // NOTE: nhmain ends in exit(); see README "Known problems".
		return 0;
	}
};

void UNetHackSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);
	GSub = this;
	KeyEvent = FPlatformProcess::GetSynchEventFromPool(false);
	Pending.Chars.Init(' ', NHRows * NHCols); Pending.Flags.Init(0, NHRows * NHCols);
	Thread = new FNetHackThread();
	RunnableThread = FRunnableThread::Create(Thread, TEXT("NetHack"));
}

void UNetHackSubsystem::Deinitialize()
{
	GSub = nullptr;
	if (KeyEvent) KeyEvent->Trigger();
	// nhmain never returns normally, so the thread is not joined here (README: Known problems).
	Super::Deinitialize();
}

void UNetHackSubsystem::SendKey(int32 Key) { Keys.Enqueue(Key); KeyEvent->Trigger(); }

int32 UNetHackSubsystem::Internal_WaitForKey()
{
	int32 K;
	while (!Keys.Dequeue(K)) { if (!GSub) return 27; KeyEvent->Wait(); }
	return K;
}

void UNetHackSubsystem::Internal_ClearMap() { FScopeLock L(&Lock); Pending.Chars.Init(' ', NHRows * NHCols); }
void UNetHackSubsystem::Internal_SetGlyph(int32 X, int32 Y, int32 Ch)
{
	if (X < 0 || X >= NHCols || Y < 0 || Y >= NHRows) return;
	FScopeLock L(&Lock); Pending.Chars[Y * NHCols + X] = (uint8)Ch;
}
void UNetHackSubsystem::Internal_AddMessage(const FString& Msg) { FScopeLock L(&Lock); Pending.Messages.Add(Msg); if (Pending.Messages.Num() > 50) Pending.Messages.RemoveAt(0); }

void UNetHackSubsystem::Internal_Publish()
{
	// Runs on the NetHack thread, so reading core state through the bridge is safe here.
	FScopeLock L(&Lock);
	nhb_fill_tiles(Pending.Flags.GetData());
	int Hx, Hy, D; nhb_hero(&Hx, &Hy, &D); Pending.Hero = FIntPoint(Hx, Hy); Pending.Depth = D;
	nhb_light Li[32]; const int N = nhb_get_lights(Li, 32);
	Pending.Lights.Reset();
	for (int i = 0; i < N && i < 32; ++i) Pending.Lights.Add(FIntVector4(Li[i].x, Li[i].y, Li[i].radius, Li[i].kind));
	Pending.Version++;
	Published = Pending;
}

bool UNetHackSubsystem::GetSnapshot(uint32 LastSeenVersion, FNetHackSnapshot& Out) const
{
	FScopeLock L(&Lock);
	if (Published.Version == LastSeenVersion) return false;
	Out = Published; return true;
}
