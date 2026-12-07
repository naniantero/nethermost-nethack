#pragma once
#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "NetHackSubsystem.h"
#include "NetHackLevelActor.generated.h"

class UInstancedStaticMeshComponent;
class UStaticMeshComponent;
class USpringArmComponent;
class UCameraComponent;
class UPointLightComponent;

/** Drop one into a level. Builds the NetHack map as 3D tiles, follows the hero with a
 *  Diablo-style camera and turns NetHack's light sources into point lights. */
UCLASS()
class NETHACKBRIDGE_API ANetHackLevelActor : public AActor
{
	GENERATED_BODY()
public:
	ANetHackLevelActor();
	virtual void BeginPlay() override;
	virtual void Tick(float Dt) override;

	/** World units per NetHack tile. */
	UPROPERTY(EditAnywhere, Category = "NetHack") float TileSize = 100.f;
	UPROPERTY(EditAnywhere, Category = "NetHack") float WallHeight = 220.f;
	UPROPERTY(EditAnywhere, Category = "Camera") float CameraDistance = 1400.f;
	UPROPERTY(EditAnywhere, Category = "Camera") float CameraPitch = -55.f;
	UPROPERTY(EditAnywhere, Category = "Camera") float CameraYaw = 45.f;
	UPROPERTY(EditAnywhere, Category = "Camera") float CameraFOV = 35.f;
	/** Tile (NetHack units) to Unreal units multiplier for light radius. */
	UPROPERTY(EditAnywhere, Category = "Lighting") float LightRadiusScale = 1.f;

private:
	void Rebuild(const FNetHackSnapshot& S);
	FVector TileToWorld(int32 X, int32 Y, float Z = 0.f) const;
	void Step(int32 Key);
	void West() { Step('h'); }  void East() { Step('l'); }
	void North() { Step('k'); } void South() { Step('j'); }
	void NW() { Step('y'); }    void NE() { Step('u'); }
	void SW() { Step('b'); }    void SE() { Step('n'); }
	void Wait() { Step('.'); }

	UPROPERTY() UInstancedStaticMeshComponent* Floors = nullptr;
	UPROPERTY() UInstancedStaticMeshComponent* Walls = nullptr;
	UPROPERTY() UInstancedStaticMeshComponent* Props = nullptr; // doors, stairs, items, monsters as markers
	UPROPERTY() UStaticMeshComponent* HeroMesh = nullptr;
	UPROPERTY() USceneComponent* Root = nullptr;
	UPROPERTY() USpringArmComponent* Arm = nullptr;
	UPROPERTY() UCameraComponent* Cam = nullptr;
	UPROPERTY() UPointLightComponent* HeroLight = nullptr;
	UPROPERTY() TArray<UPointLightComponent*> LightPool;
	uint32 SeenVersion = 0;
};
