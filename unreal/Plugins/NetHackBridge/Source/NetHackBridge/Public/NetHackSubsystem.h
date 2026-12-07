#pragma once
#include "CoreMinimal.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "HAL/Runnable.h"
#include "NetHackSubsystem.generated.h"

constexpr int32 NHCols = 80;
constexpr int32 NHRows = 21;

/** Immutable copy of what NetHack currently shows; safe to read on the game thread. */
struct FNetHackSnapshot
{
	uint32 Version = 0;
	TArray<uint8> Chars;   // NHRows*NHCols, ASCII ttychar of each map glyph
	TArray<uint8> Flags;   // NHRows*NHCols, NHB_* bits (see bridge/nhbridge.h)
	TArray<FIntVector4> Lights; // x, y, radius, kind
	FIntPoint Hero = FIntPoint::ZeroValue;
	int32 Depth = 1;
	TArray<FString> Messages;
};

UCLASS()
class NETHACKBRIDGE_API UNetHackSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()
public:
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;

	/** Queue one NetHack key (e.g. 'h','j','k','l','y','u','b','n','.'). */
	void SendKey(int32 Key);
	/** Latest snapshot; returns false if unchanged since LastSeenVersion. */
	bool GetSnapshot(uint32 LastSeenVersion, FNetHackSnapshot& Out) const;

	// Called from the NetHack thread by the shim callback. Not for gameplay code.
	int32 Internal_WaitForKey();
	void Internal_Publish();
	void Internal_SetGlyph(int32 X, int32 Y, int32 Ch);
	void Internal_ClearMap();
	void Internal_AddMessage(const FString& Msg);

private:
	class FNetHackThread* Thread = nullptr;
	class FRunnableThread* RunnableThread = nullptr;
	mutable FCriticalSection Lock;
	FNetHackSnapshot Pending, Published;
	class FEvent* KeyEvent = nullptr;
	TQueue<int32, EQueueMode::Mpsc> Keys;
	friend class FNetHackThread;
};
