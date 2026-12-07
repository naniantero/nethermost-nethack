using System.IO;
using UnrealBuildTool;

public class NetHackBridge : ModuleRules
{
	public NetHackBridge(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine", "InputCore" });

		// Repo layout: <repo>/unreal/Plugins/NetHackBridge/Source/NetHackBridge
		string Repo = Path.GetFullPath(Path.Combine(ModuleDirectory, "..", "..", "..", "..", ".."));
		PublicIncludePaths.Add(Path.Combine(Repo, "bridge"));

		// Built by host/build.sh and bridge/build.sh; libnh.a is the NetHack core + shim windowport.
		PublicAdditionalLibraries.Add(Path.Combine(Repo, "third_party", "NetHack", "src", "libnh.a"));
		PublicAdditionalLibraries.Add(Path.Combine(Repo, "bridge", "libnhbridge.a"));

		// Where nhdat/sysconf/symbols live; staged next to the game at packaging time.
		PublicDefinitions.Add("NETHACK_RUNTIME_DIR=\"" + Path.Combine(Repo, "runtime").Replace("\\", "/") + "\"");
	}
}
