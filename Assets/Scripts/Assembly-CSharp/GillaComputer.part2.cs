// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using UnityEngine;

public partial class GillaComputer : MonoBehaviour
{
    static GillaComputer()
    {
        PageNames = new string[] { "CODE", "COLOR", "SETTINGS", "PARTY", "AUDIO" };
        BaseMap = Shader.PropertyToID("_BaseMap");
        // The default colour code (0-9 per channel): the green fur, from the shipped build's static array data.
        rgb = new int[] { 3, 6, 1 };
        typed = "";
        Silver = new Color32[]
        {
            new Color32(255, 255, 255, 255),
            new Color32(200, 200, 200, 255),
            new Color32(140, 140, 140, 255)
        };
        Heading = new Color32[]
        {
            new Color32(170, 170, 170, 255),
            new Color32(205, 205, 205, 255),
            new Color32(232, 232, 232, 255),
            new Color32(252, 252, 252, 255)
        };
        Milk = new Color32[]
        {
            new Color32(255, 255, 255, 255),
            new Color32(205, 205, 205, 255)
        };
        Orange = new Color32[]
        {
            new Color32(255, 190, 105, 255),
            new Color32(240, 120, 25, 255)
        };
        Lime = new Color32[]
        {
            new Color32(140, 255, 110, 255),
            new Color32(40, 215, 40, 255)
        };
        Grey = new Color32[]
        {
            new Color32(226, 226, 226, 255),
            new Color32(196, 196, 196, 255)
        };
        Dim = new Color32[]
        {
            new Color32(124, 124, 124, 255),
            new Color32(94, 94, 94, 255)
        };
        Shadow = new Color32(48, 48, 48, 255);
        Divider = new Color32(56, 56, 56, 255);
        Cursor = new Color32(116, 116, 116, 255);
        Channels = new Color32[][]
        {
            new Color32[] { new Color32(255, 120, 70, 255), new Color32(255, 60, 20, 255) },
            new Color32[] { new Color32(120, 255, 100, 255), new Color32(40, 225, 30, 255) },
            new Color32[] { new Color32(90, 90, 255, 255), new Color32(40, 40, 245, 255) }
        };
        Corner = new Bounds(new Vector3(-9.25f, 1.2f, 62.575f), new Vector3(4.9f, 3.6f, 4.75f));
    }

    private static ScreenFont Load(TextAsset baked)
    {
        ScreenFont font = null;
        if (baked != null)
        {
            font = new ScreenFont(baked.text);
        }
        return font;
    }

    // The game's version as it's shown (the computer's footer, the loading screen): v82. The rooms' own
    // version, which keeps different builds apart, is NetworkBootstrap.NetVersion.
    public const int Version = 82;

    // The build's number from its stamp (Resources/GillaBuildStamp.json, "code": 487427), as the newer
    // build's computer shows it; else the start of the player build's GUID, or "editor".
    private static string buildCode;

    public static string Build
    {
        get
        {
            if (buildCode == null)
            {
                buildCode = "";
                TextAsset stamp = Resources.Load<TextAsset>("GillaBuildStamp");
                if (stamp != null)
                {
                    try
                    {
                        GillaIntegrity.Stamp s = JsonUtility.FromJson<GillaIntegrity.Stamp>(stamp.text);
                        if (s != null && s.code > 0) buildCode = s.code.ToString();
                    }
                    catch (Exception) { }
                }
            }
            if (buildCode.Length > 0) return buildCode;
            if (string.IsNullOrEmpty(Application.buildGUID))
            {
                return "editor";
            }
            if (Application.buildGUID.Trim('0').Length == 0)
            {
                return "editor";
            }
            string guid = Application.buildGUID;
            return guid.Substring(0, Math.Min(Application.buildGUID.Length, 6));
        }
    }

    private int Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred)
    {
        int width;
        if (font == null)
        {
            int scale = style.scale;
            if (scale < 2)
            {
                scale = 1;
            }
            width = PixelFont.Measure(line, scale);
            if (centred)
            {
                x -= width / 2;
            }
            PixelFont.Draw(px, 320, 240, x, y, line, style.colours[0], scale);
        }
        else if (centred)
        {
            width = font.DrawCentred(px, 320, 240, x, y, line, style);
        }
        else
        {
            width = font.Draw(px, 320, 240, x, y, line, style);
        }
        return width;
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, 320, 240, x, y, w, h, colour);
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            if (Application.isPlaying)
            {
                Destroy(tex);
                return;
            }
            DestroyImmediate(tex);
        }
    }
}
