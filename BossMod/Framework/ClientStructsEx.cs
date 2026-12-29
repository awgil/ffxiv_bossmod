using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Control.MoveControl;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BossMod;

internal static class ClientStructsEx
{
    public static bool IsValidAllianceMember(this PartyMember member) => (member.Flags & 1) != 0;

    extension(ref Character c)
    {
        public ref MoveControllerEx MoveControllerEx => ref Unsafe.As<MoveController, MoveControllerEx>(ref c.MoveController);
    }
}

[StructLayout(LayoutKind.Explicit, Size = 0x440)]
internal partial struct MoveControllerEx
{
    [FieldOffset(0)] public MoveController Original;

    [FieldOffset(0x1C0)] public InterpolationState Interpolation;

    [StructLayout(LayoutKind.Explicit, Size = 0x88)]
    public partial struct InterpolationState
    {
        [FieldOffset(0x10)] public float DesiredRotation;
        [FieldOffset(0x14)] public float OriginalRotation;
        [FieldOffset(0x40)] public bool RotationInterpolationInProgress;
    }
}

[StructLayout(LayoutKind.Explicit, Size = 0x76F0)]
internal unsafe partial struct ControlEx
{
    [FieldOffset(0x7118)] public float BaseMoveSpeed;

    public static ControlEx* Instance() => (ControlEx*)Control.Instance();
}

[StructLayout(LayoutKind.Explicit, Size = 0x18)]
public struct PlayerMoveControllerFlyInput
{
    [FieldOffset(0x0)] public float Forward;
    [FieldOffset(0x4)] public float Left;
    [FieldOffset(0x8)] public float Up;
    [FieldOffset(0xC)] public float Turn;
    [FieldOffset(0x10)] public float u10;
    [FieldOffset(0x14)] public byte DirMode;
    [FieldOffset(0x15)] public byte HaveBackwardOrStrafe;
}

[StructLayout(LayoutKind.Explicit, Size = 0x140)]
public struct MoveControllerSubMemberForMine
{
    [FieldOffset(0x94)] public byte Spinning;
}

[StructLayout(LayoutKind.Explicit, Size = 0x2370)]
public struct CharacterEx
{
    [FieldOffset(0x3C0)] public float RotationRaw;
    [MarshalAs(UnmanagedType.U1)]
    [FieldOffset(0x3F0)] public bool RotationIsInterpolated;
}

// Client::Graphics::Scene::CameraManager
// camera shake offsets are added to the active camera's transform when calculating final view matrix
// they are recalculated every frame if "Enable camera effects when initiating actions" is enabled
[StructLayout(LayoutKind.Explicit, Size = 0x130)]
internal struct SceneCameraManagerEx
{
    [FieldOffset(0x10)] public Vector3 VfxShakePosition;
    [FieldOffset(0x20)] public Vector3 TimelineShakePosition;
    [FieldOffset(0x30)] public Vector3 VfxShakeRotation;
    [FieldOffset(0x40)] public Vector3 TimelineShakeRotation;
}
