namespace SixtarGateMod.Features;

/// <summary>Screen rectangle in IMGUI pixels (origin top-left). Plain managed math, unlike UnityEngine.Rect.</summary>
public readonly record struct Box(float X, float Y, float W, float H)
{
    public float XMax => X + W;
    public float YMax => Y + H;
}
