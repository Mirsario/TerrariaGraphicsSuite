using Terraria.ModLoader;

namespace TerrariaGraphicsSuite;

public sealed class GraphicsMod : Mod
{
    public static GraphicsMod Instance { get; private set; } = null!;

    public GraphicsMod()
    {
        Instance = this;
    }
}
