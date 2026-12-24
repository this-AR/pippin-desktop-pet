using System.Drawing;

public static class Art
{
    public static readonly string[] Names = {
        "Sprout bunny", "Ginger kitten", "Berry panda", "Meshy bunny",
        "Ember dragon", "Orbit bot", "Midnight wolf", "Beat shark"
    };

    public static bool Valid(int id)
    {
        return id >= 0 && id < Names.Length && (id != 3 || HasMeshy);
    }

    public static bool HasMeshy { get { return MeshArt.Available; } }

    public static readonly string[] Hints = {
        "Click to grow a patch of daisies.",
        "Click to play with a ball of yarn.",
        "Click to offer a strawberry.",
        "Click for two hops and a shower of hearts.",
        "Click for a tiny fire sneeze.",
        "Click for a rocket launch.",
        "Click to howl at the moon.",
        "Click for a bubble dance."
    };

    public static void Draw(Graphics g, float seconds, string action, float progress, bool left, int design)
    {
        MeshArt.Draw(g,seconds,action,progress,left,design);
    }
}
