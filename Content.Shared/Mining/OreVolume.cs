using Content.Shared.Item;
using Robust.Shared.Prototypes;

namespace Content.Shared.Mining;

public static class OreVolume
{

    public const float MinCubicMeters = 0.0247f;


    public const float MaxCubicMeters = 1f;

    public static readonly ProtoId<ItemSizePrototype>[] Sizes =
    {
        "Tiny",
        "Small",
        "Normal",
        "Large",
        "Huge",
        "Ginormous",
    };

    public static ProtoId<ItemSizePrototype> SizeForVolume(float cubicMeters)
    {
        var ratio = Math.Clamp((cubicMeters - MinCubicMeters) / (MaxCubicMeters - MinCubicMeters), 0f, 1f);


        var index = (int)MathF.Round(ratio * (Sizes.Length - 1));
        index = Math.Clamp(index, 0, Sizes.Length - 1);
        return Sizes[index];
    }

    public static int CountForVolume(float cubicMeters, float chunkVolume)
    {
        if (chunkVolume <= 0f)
            return 1;

        return Math.Max(1, (int)MathF.Ceiling(cubicMeters / chunkVolume));
    }
}

