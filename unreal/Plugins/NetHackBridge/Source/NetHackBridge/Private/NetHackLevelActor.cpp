// UNTESTED: written without an Unreal install.
#include "NetHackLevelActor.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Camera/CameraComponent.h"
#include "GameFramework/SpringArmComponent.h"
#include "GameFramework/PlayerController.h"
#include "Components/InputComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/StaticMesh.h"
#include "Kismet/GameplayStatics.h"
#include "UObject/ConstructorHelpers.h"
#include "nhbridge.h"

ANetHackLevelActor::ANetHackLevelActor()
{
	PrimaryActorTick.bCanEverTick = true;
	Root = CreateDefaultSubobject<USceneComponent>(TEXT("Root")); SetRootComponent(Root);

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Sphere(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
	auto MakeISM = [&](const TCHAR* Name) {
		auto* C = CreateDefaultSubobject<UInstancedStaticMeshComponent>(Name);
		C->SetupAttachment(Root); if (Cube.Succeeded()) C->SetStaticMesh(Cube.Object); return C; };
	Floors = MakeISM(TEXT("Floors")); Walls = MakeISM(TEXT("Walls")); Props = MakeISM(TEXT("Props"));
	Props->SetCollisionEnabled(ECollisionEnabled::NoCollision); Floors->SetCollisionEnabled(ECollisionEnabled::NoCollision);

	HeroMesh = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Hero"));
	HeroMesh->SetupAttachment(Root); if (Sphere.Succeeded()) HeroMesh->SetStaticMesh(Sphere.Object);
	HeroMesh->SetWorldScale3D(FVector(0.6f));

	HeroLight = CreateDefaultSubobject<UPointLightComponent>(TEXT("HeroLight"));
	HeroLight->SetupAttachment(HeroMesh); HeroLight->SetRelativeLocation(FVector(0, 0, 120)); HeroLight->SetIntensity(8000.f);
	HeroLight->SetAttenuationRadius(450.f); HeroLight->SetCastShadows(true);

	Arm = CreateDefaultSubobject<USpringArmComponent>(TEXT("Arm"));
	Arm->SetupAttachment(HeroMesh); Arm->bDoCollisionTest = false; Arm->bEnableCameraLag = true; Arm->CameraLagSpeed = 8.f;
	Arm->bUsePawnControlRotation = false; Arm->SetUsingAbsoluteRotation(true);
	Cam = CreateDefaultSubobject<UCameraComponent>(TEXT("Cam"));
	Cam->SetupAttachment(Arm, USpringArmComponent::SocketName);
}

void ANetHackLevelActor::BeginPlay()
{
	Super::BeginPlay();
	Arm->TargetArmLength = CameraDistance;
	Arm->SetWorldRotation(FRotator(CameraPitch, CameraYaw, 0.f));
	Cam->SetFieldOfView(CameraFOV);

	if (APlayerController* PC = UGameplayStatics::GetPlayerController(this, 0))
	{
		EnableInput(PC); PC->SetViewTarget(this);
		InputComponent->BindKey(EKeys::H, IE_Pressed, this, &ANetHackLevelActor::West);
		InputComponent->BindKey(EKeys::L, IE_Pressed, this, &ANetHackLevelActor::East);
		InputComponent->BindKey(EKeys::K, IE_Pressed, this, &ANetHackLevelActor::North);
		InputComponent->BindKey(EKeys::J, IE_Pressed, this, &ANetHackLevelActor::South);
		InputComponent->BindKey(EKeys::Y, IE_Pressed, this, &ANetHackLevelActor::NW);
		InputComponent->BindKey(EKeys::U, IE_Pressed, this, &ANetHackLevelActor::NE);
		InputComponent->BindKey(EKeys::B, IE_Pressed, this, &ANetHackLevelActor::SW);
		InputComponent->BindKey(EKeys::N, IE_Pressed, this, &ANetHackLevelActor::SE);
		InputComponent->BindKey(EKeys::Period, IE_Pressed, this, &ANetHackLevelActor::Wait);
	}
}

void ANetHackLevelActor::Step(int32 Key)
{
	if (UNetHackSubsystem* S = GetGameInstance()->GetSubsystem<UNetHackSubsystem>()) S->SendKey(Key);
}

// NetHack y grows downward (row 0 at the top); map it so north is +X in the world.
FVector ANetHackLevelActor::TileToWorld(int32 X, int32 Y, float Z) const
{
	return FVector(-Y * TileSize, X * TileSize, Z);
}

void ANetHackLevelActor::Tick(float Dt)
{
	Super::Tick(Dt);
	UNetHackSubsystem* S = GetGameInstance()->GetSubsystem<UNetHackSubsystem>();
	FNetHackSnapshot Snap;
	if (S && S->GetSnapshot(SeenVersion, Snap)) { SeenVersion = Snap.Version; Rebuild(Snap); }
}

void ANetHackLevelActor::Rebuild(const FNetHackSnapshot& S)
{
	Floors->ClearInstances(); Walls->ClearInstances(); Props->ClearInstances();
	const FVector FloorScale(TileSize / 100.f, TileSize / 100.f, 0.1f);
	const FVector WallScale(TileSize / 100.f, TileSize / 100.f, WallHeight / 100.f);
	const FVector PropScale(0.35f, 0.35f, 0.35f);

	for (int32 Y = 0; Y < NHRows; ++Y)
		for (int32 X = 0; X < NHCols; ++X)
		{
			const uint8 Ch = S.Chars[Y * NHCols + X], F = S.Flags[Y * NHCols + X];
			if (Ch == ' ' || !(F & (NHB_SEEN | NHB_CANSEE))) continue; // unseen = black
			const bool bWall = (Ch == '|' || Ch == '-');
			if (bWall) Walls->AddInstance(FTransform(FRotator::ZeroRotator, TileToWorld(X, Y, WallHeight * 0.5f), WallScale));
			else
			{
				Floors->AddInstance(FTransform(FRotator::ZeroRotator, TileToWorld(X, Y, -5.f), FloorScale));
				if (Ch != '.' && Ch != '#' && Ch != '@') // door, stairs, items, monsters: marker cube for now
					Props->AddInstance(FTransform(FRotator::ZeroRotator, TileToWorld(X, Y, 40.f), PropScale));
			}
		}

	HeroMesh->SetWorldLocation(TileToWorld(S.Hero.X, S.Hero.Y, 60.f));

	// Light sources from NetHack's light.c list -> pooled point lights.
	while (LightPool.Num() < S.Lights.Num())
	{
		auto* L = NewObject<UPointLightComponent>(this); L->SetupAttachment(Root); L->RegisterComponent();
		L->SetIntensity(6000.f); L->SetLightColor(FLinearColor(1.f, 0.7f, 0.4f)); LightPool.Add(L);
	}
	for (int32 i = 0; i < LightPool.Num(); ++i)
	{
		const bool bUsed = i < S.Lights.Num();
		LightPool[i]->SetVisibility(bUsed);
		if (!bUsed) continue;
		const FIntVector4& Li = S.Lights[i];
		LightPool[i]->SetWorldLocation(TileToWorld(Li.X, Li.Y, 120.f));
		LightPool[i]->SetAttenuationRadius(FMath::Max(1, Li.Z) * TileSize * LightRadiusScale);
	}
}
