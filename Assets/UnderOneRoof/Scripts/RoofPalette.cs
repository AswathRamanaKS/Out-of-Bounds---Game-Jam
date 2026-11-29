using UnityEngine;

public static class RoofPalette
{
    public static Color Ink => Hex("17232E");
    public static Color Wood => Hex("665044");
    public static Color Wall => Hex("52656A");
    public static Color Cream => Hex("E9DDC6");
    public static Color Silk => Hex("A3E4DE");
    public static Color Amber => Hex("EAB772");
    public static Color Danger => Hex("E38E7D");
    public static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var c); return c; }
}
