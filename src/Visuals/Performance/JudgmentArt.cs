using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace Lily.Visuals;

internal static class JudgmentArt
{
    private static Texture2D? _english;
    internal static Texture2D PlateTexture(Texture2D sheet, Plate plate, out Vector2 origin)
    {
        if (plate is Plate.Writ or Plate.Signet && LocManager.Instance.Language!="zhs")
        {
            _english??=GD.Load<Texture2D>("res://lily/images/ui/atelier/verdict_en.png");
            if (_english!=null)
            {
                origin=new Vector2(plate==Plate.Writ ? 0 : 320,0);
                return _english;
            }
        }
        int i=(int)plate;
        origin=new Vector2((i&7)*320,((i>>3)&7)*320);
        return sheet;
    }
}
