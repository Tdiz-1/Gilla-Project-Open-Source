// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (Cpp2IL ISIL + raw ARM64): part of GillaLivCamera (split across partial files).
// The camera's own screen: the 320x200 page (tex / px) it draws for its touch screen, with LIV's picture
// shown through it (Gilla/LivScreen's _Preview inside _PreviewBox), and its tally lamp.
using System;
using System.Collections.Generic;
using System.Globalization;
using Liv.Lck;
using UnityEngine;

public partial class GillaLivCamera
{
    // LIV's setup steps over the preview (checking, the pairing code, picking where to stream, trouble).
    private void DrawStreamSteps()
    {
        if (streamNow) return;
        int step = (int)streamStep;
        if (step > 6 || ((1 << step) & 0x4E) == 0) return; // Checking, Code, Pick, Trouble
        PixelFont.Fill(px, 320, 200, Preview.x, Preview.y, Preview.width, Preview.height, G(8));
        int cx = (int)(Preview.x + Preview.width * 0.5f);
        int top = Preview.y;
        ScreenFont.Style grey = new ScreenFont.Style { scale = 1, colours = Grey };
        switch (streamStep)
        {
            case StreamStep.Code:
                Line(text, cx, top + 8, "PAIR GILLA WITH LIV HUB", new ScreenFont.Style { scale = 1, bold = true, colours = Orange });
                if (livDown)
                {
                    Line(text, cx, top + 30, "NO CODES FROM LIV RIGHT NOW", new ScreenFont.Style { scale = 1, bold = true, colours = Orange });
                    Line(text, cx, top + 44, "IT'S ON LIV'S END, NOT GILLA'S", new ScreenFont.Style { scale = 1, colours = Milk });
                    Line(text, cx, top + 64, "YOUR CODE WILL SHOW UP HERE", grey);
                    Line(text, cx, top + 75, "AS SOON AS LIV FIXES IT", grey);
                }
                else
                {
                    Line(text, cx, top + 26, streamCode ?? "...", new ScreenFont.Style { scale = 3, bold = true, colours = Silver, shadow = Shadow });
                    Line(text, cx, top + 58, "ON YOUR QUEST, OPEN LIV HUB", grey);
                    Line(text, cx, top + 69, "GO TO LIV CAMERA GAMES", grey);
                    Line(text, cx, top + 80, "AND TYPE IN THIS CODE", grey);
                }
                break;
            case StreamStep.Checking:
                Line(text, cx, top + 42, "LIVE STREAMING", new ScreenFont.Style { scale = 1, bold = true, colours = Orange });
                Line(text, cx, top + 58, "ASKING LIV...", new ScreenFont.Style { scale = 1, colours = Milk });
                break;
            case StreamStep.Pick:
                Line(text, cx, top + 14, "PAIRED!", new ScreenFont.Style { scale = 2, bold = true, colours = Lime, shadow = Shadow });
                Line(text, cx, top + 40, "NOW IN LIV HUB, PICK WHERE", new ScreenFont.Style { scale = 1, colours = Milk });
                Line(text, cx, top + 51, "TO STREAM: YOUTUBE OR TWITCH", new ScreenFont.Style { scale = 1, colours = Milk });
                Line(text, cx, top + 69, "THEN COME BACK HERE", grey);
                break;
            case StreamStep.Trouble:
                Line(text, cx, top + 36, streamTrouble ?? "SOMETHING WENT WRONG", new ScreenFont.Style { scale = 1, bold = true, colours = Orange });
                Line(text, cx, top + 52, streamHint ?? "PRESS STREAM TO TRY AGAIN", grey);
                if (streamDetail != null)
                {
                    Line(text, cx, top + 68, "LIV: " + streamDetail, new ScreenFont.Style { scale = 1, colours = Dim });
                    // RECOVERY: the build draws this foot only when there's a detail (and then says TRY AGAIN, not CLOSE).
                    Line(text, cx, top + Preview.height - 14, "PRESS STREAM TO TRY AGAIN", new ScreenFont.Style { scale = 1, colours = Dim });
                }
                return;
        }
        Line(text, cx, top + Preview.height - 14, "PRESS STREAM TO CLOSE", new ScreenFont.Style { scale = 1, colours = Dim });
    }

    // The red lamp: lit while recording, dark for the last quarter of every second (and while not recording).
    private void Tally(bool recording)
    {
        if (body == null || tallySlot < 0) return;
        if (tallyBlock == null) tallyBlock = new MaterialPropertyBlock();
        bool dark = !recording || Mathf.Repeat(Time.unscaledTime, 1f) >= 0.75f;
        tallyBlock.SetColor(BaseColor, dark ? new Color(0.3f, 0.03f, 0.02f, 1f) : new Color(3f, 0.18f, 0.12f, 1f));
        body.SetPropertyBlock(tallyBlock, tallySlot);
    }

    private string Seconds(TimeSpan t)
    {
        return ((int)t.TotalMinutes).ToString() + ":" + t.Seconds.ToString("00");
    }

    // Draws the page again when anything on it changed (at most ten times a second), and hands it to the screen.
    private void Redraw()
    {
        if (tex != null && !dirty && Time.unscaledTime < nextDraw) return;
        bool recording = recNow;
        dirty = false;
        nextDraw = Time.unscaledTime + 0.1f;
        bool live = awake && seen != null;
        float now = Time.unscaledTime;
        string time = "";
        if (recording && service != null)
        {
            time = Seconds(service.GetRecordingDuration().Result);
        }
        float beat = Mathf.Repeat(now, 1f);
        string pressed = now < pressedUntil ? pressedId : "";
        bool flash = now < flashUntil;
        string key = string.Concat(new string[]
        {
            awake ? "A" : "a",
            docked ? "D" : "d",
            live ? "L" : "l",
            ((int)mode).ToString(),
            fov[(int)mode].ToString(),
            "|",
            smooth[0].ToString(),
            smooth[1].ToString(),
            distance.ToString(),
            selfieBack.ToString(),
            thirdFront.ToString(),
            mic.ToString(),
            portrait.ToString(),
            QualityName,
            "|",
            recording.ToString(),
            time,
            (recording && beat < 0.6f).ToString(),
            Saving.ToString(),
            "|",
            Time.unscaledTime < noticeUntil ? notice : null,
            "|",
            pressed,
            flash.ToString(),
            trouble,
            "|",
            streamStep.ToString(),
            streamCode,
            livDown.ToString(),
            streamTrouble,
            streamHint,
            streamNow.ToString(),
            StreamTime(),
            (streamNow && beat < 0.6f).ToString()
        });
        if (key == shown && tex != null) return;
        shown = key;
        if (tex == null)
        {
            Texture2D page = new Texture2D(320, 200, TextureFormat.RGBA32, true);
            page.filterMode = FilterMode.Point;
            page.wrapMode = TextureWrapMode.Clamp;
            page.name = "GillaLivCamera";
            tex = page;
            px = new Color32[320 * 200];
        }
        if (title == null) title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        if (text == null) text = textFont != null ? new ScreenFont(textFont.text) : null;
        GillaBoardLook.Clear(px, 320, 200);
        if (awake) DrawCamera(live, recording, time, beat < 0.6f, pressed, flash);
        else DrawStandby();
        tex.SetPixels32(px);
        tex.Apply(true);
        if (body == null || screenSlot < 0) return;
        if (screenBlock == null) screenBlock = new MaterialPropertyBlock();
        screenBlock.SetTexture(BaseMap, tex);
        if (seen != null) screenBlock.SetTexture(PreviewTex, seen);
        screenBlock.SetFloat(PreviewOn, live ? 1f : 0f);
        RectInt p = Picture;
        screenBlock.SetVector(PreviewBox, new Vector4(p.xMin / 320f, 1f - p.yMax / 200f, p.xMax / 320f, 1f - p.yMin / 200f));
        body.SetPropertyBlock(screenBlock, screenSlot);
    }

    // RECOVERY: kept for project callers (not in build): GillaUiShotsTest calls Redraw(true) by reflection.
    private void Redraw(bool force)
    {
        if (force)
        {
            dirty = true;
            shown = null;
        }
        Redraw();
    }

    // Asleep (on its stand, or put down): GillaCAM and what to do.
    private void DrawStandby()
    {
        GillaBoardLook.Frame(px, 320, 200, 3);
        Line(title, 160, 52, "GillaCAM", new ScreenFont.Style { scale = 3, slant = 0.25f, colours = Silver, shadow = Shadow });
        Line(text, 160, 98, docked ? "PICK ME UP TO FILM" : "COME BACK TO FILM", new ScreenFont.Style { scale = 1, bold = true, colours = Lime });
        Line(text, 160, 114, "VIDEOS AND PHOTOS GO TO", new ScreenFont.Style { scale = 1, colours = Orange });
        Line(text, 160, 125, "YOUR HEADSET'S GALLERY", new ScreenFont.Style { scale = 1, colours = Orange });
        if (trouble != null)
        {
            Line(text, 160, 150, trouble, new ScreenFont.Style { scale = 1, colours = Orange });
        }
    }

    private void DrawCamera(bool live, bool recording, string time, bool blink, string pressed, bool flash)
    {
        RectInt p = Picture;
        // The preview: see-through where LIV's picture shows (live), near-black around it.
        for (int y = Preview.yMin; y < Preview.yMax; y++)
        {
            for (int x = Preview.xMin; x < Preview.xMax; x++)
            {
                px[(199 - y) * 320 + x] = live && p.Contains(new Vector2Int(x, y)) ? Clear : G(6);
            }
        }
        Outline(Preview.x - 1, Preview.y - 1, Preview.width + 2, Preview.height + 2, GillaBoardLook.Edge);
        if (portrait)
        {
            // the tall picture's sides
            PixelFont.Fill(px, 320, 200, p.x - 1, p.y, 1, p.height, GillaBoardLook.Edge);
            PixelFont.Fill(px, 320, 200, p.xMax, p.y, 1, p.height, GillaBoardLook.Edge);
        }
        if (!live)
        {
            Line(text, (int)(Preview.x + Preview.width * 0.5f), (int)(Preview.y + Preview.height * 0.5f) - 4, trouble ?? "STARTING...", new ScreenFont.Style { scale = 1, colours = Orange });
        }

        // STREAM (top right)
        RectInt streamBox = Buttons[13].Item2;
        int step = (int)streamStep;
        Color32 streamFill = streamNow ? RecFill : (uint)(step - 1) < 4u ? PickedFill : ButtonFill;
        Button(streamBox, streamFill, pressed == "STREAM");
        string streamWord;
        Color32[] streamColours;
        if (streamNow)
        {
            streamWord = "END LIVE";
            streamColours = Milk;
        }
        else
        {
            streamWord = streamStep == StreamStep.Ready ? "GO LIVE" : "STREAM";
            if ((uint)(step - 1) < 3u || streamStep == StreamStep.Ready) streamColours = Lime;
            else if (streamStep == StreamStep.Trouble) streamColours = Orange;
            else streamColours = Milk;
        }
        Line(text, (int)(streamBox.x + streamBox.width / 2f), streamBox.y + 8, streamWord, new ScreenFont.Style { scale = 1, bold = true, colours = streamColours });

        // the three modes
        string[] tabs = new string[] { "SELFIE", "1ST PERSON", "3RD PERSON" };
        for (int i = 0; i < 3; i++)
        {
            RectInt b = Buttons[i].Item2;
            bool picked = i == (int)mode;
            Button(b, picked ? PickedFill : ButtonFill, pressed == Buttons[i].Item1);
            Line(text, (int)(b.x + b.width / 2f), b.y + 8, tabs[i], new ScreenFont.Style { scale = 1, bold = picked, colours = picked ? Milk : Dim });
        }

        // the two rows on the right
        Line(text, 266, 32, "FOV", new ScreenFont.Style { scale = 1, colours = Orange });
        Stepper(3, fov[(int)mode].ToString(), pressed);
        Line(text, 266, 88, mode == Mode.ThirdPerson ? "DISTANCE M" : "SMOOTH", new ScreenFont.Style { scale = 1, colours = Orange });
        Stepper(5, mode == Mode.ThirdPerson ? distance.ToString("0.0", CultureInfo.InvariantCulture) : smooth[(int)mode].ToString(), pressed);

        // PORTRAIT
        RectInt tall = Buttons[12].Item2;
        Button(tall, portrait ? PickedFill : ButtonFill, pressed == "PORTRAIT");
        Color32[] tallColours = recording || streamNow ? Dim : portrait ? Lime : Grey;
        Line(text, (int)(tall.x + tall.width / 2f), tall.y + 6, portrait ? "PORTRAIT ON" : "PORTRAIT OFF", new ScreenFont.Style { scale = 1, bold = portrait, colours = tallColours });

        // the foot: MIC, FLIP, the quality, PHOTO
        Foot(7, "MIC", mic ? "ON" : "OFF", mic ? Lime : Dim, pressed);
        string flip;
        Color32[] flipColours = Milk;
        if (mode == Mode.Selfie) flip = selfieBack ? "BACK" : "FRONT";
        else if (mode == Mode.ThirdPerson) flip = thirdFront ? "FRONT" : "BEHIND";
        else
        {
            flip = "-";
            if (mode == Mode.FirstPerson) flipColours = Dim;
        }
        Foot(8, "FLIP", flip, flipColours, pressed);
        string size = "VIDEO";
        if (options != null && options.Count > 0)
        {
            CameraTrackDescriptor d = options[qualityAt].RecordingCameraTrackDescriptor;
            size = Mathf.Min((float)d.CameraResolutionDescriptor.Width, (float)d.CameraResolutionDescriptor.Height).ToString() + "P" + d.Framerate.ToString();
        }
        string named = QualityName == "" ? "SD" : QualityName;
        Foot(9, named, size, recording || streamNow ? Dim : Milk, pressed);
        Foot(10, "PHOTO", "", Milk, pressed);

        // REC / STOP
        RectInt rec = Buttons[11].Item2;
        Button(rec, recording ? RecFill : ButtonFill, pressed == "REC");
        if (!recording && Saving)
        {
            Line(text, (int)(rec.x + rec.width / 2f), rec.y + 18, "SAVING", new ScreenFont.Style { scale = 2, bold = true, colours = Dim, shadow = Shadow });
        }
        else
        {
            // a red dot (REC), or a white square (STOP)
            PixelFont.Fill(px, 320, 200, rec.x + 14, rec.y + 16, 12, 12, recording ? new Color32(255, 255, 255, 255) : Red[1]);
            if (!recording) Round(rec.x + 14, rec.y + 16, 12);
            Line(text, rec.x + 62, rec.y + 18, recording ? "STOP" : "REC", new ScreenFont.Style { scale = 2, bold = true, colours = recording ? Milk : Red, shadow = Shadow });
        }

        if (!streamNow) DrawStreamSteps();

        // the tag over the picture's top left: LIVE and the time, REC and the time, or PREVIEW
        if (streamNow)
        {
            string said = "LIVE " + StreamTime();
            PixelFont.Fill(px, 320, 200, p.x + 2, p.y + 2, Mathf.Min(p.width - 4, 70), 13, Band);
            if (blink)
            {
                PixelFont.Fill(px, 320, 200, p.x + 5, p.y + 5, 7, 7, Red[1]);
                Round(p.x + 5, p.y + 5, 7);
            }
            Line(text, p.x + 15, p.y + 5, said, new ScreenFont.Style { scale = 1, bold = true, colours = Red }, false);
        }
        else if (recording)
        {
            PixelFont.Fill(px, 320, 200, p.x + 2, p.y + 2, Mathf.Min(p.width - 4, 66), 13, Band);
            if (blink)
            {
                PixelFont.Fill(px, 320, 200, p.x + 5, p.y + 5, 7, 7, Red[1]);
                Round(p.x + 5, p.y + 5, 7);
            }
            Line(text, p.x + 15, p.y + 5, "REC " + time, new ScreenFont.Style { scale = 1, colours = Red }, false);
        }
        else if (live && !(step <= 6 && ((1 << step) & 0x4E) != 0))
        {
            PixelFont.Fill(px, 320, 200, p.x + 2, p.y + 2, Mathf.Min(p.width - 4, 48), 13, Band);
            Line(text, p.x + 5, p.y + 5, "PREVIEW", new ScreenFont.Style { scale = 1, colours = Lime }, false);
        }

        // what it says, on a band across the middle of the preview
        if (Time.unscaledTime < noticeUntil && notice != null)
        {
            int mid = (int)(Preview.y + Preview.height * 0.5f);
            PixelFont.Fill(px, 320, 200, Preview.x, mid - 9, Preview.width, 18, Band);
            Line(text, (int)(Preview.x + Preview.width * 0.5f), mid - 4, notice, new ScreenFont.Style { scale = 1, bold = true, colours = noticeColours ?? Milk });
        }

        // the shutter's flash: the picture goes white
        if (flash)
        {
            Color32 white = new Color32(255, 255, 255, 255);
            for (int y = p.yMin; y < p.yMax; y++)
            {
                for (int x = p.xMin; x < p.xMax; x++)
                {
                    px[(199 - y) * 320 + x] = white;
                }
            }
        }
    }

    private void Button(RectInt box, Color32 fill, bool down)
    {
        PixelFont.Fill(px, 320, 200, box.x, box.y, box.width, box.height, down ? ButtonLit : fill);
        Outline(box.x, box.y, box.width, box.height, GillaBoardLook.Edge);
    }

    private void Outline(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, 320, 200, x, y, w, 1, colour);
        PixelFont.Fill(px, 320, 200, x, y + h - 1, w, 1, colour);
        PixelFont.Fill(px, 320, 200, x, y, 1, h, colour);
        PixelFont.Fill(px, 320, 200, x + w - 1, y, 1, h, colour);
    }

    // A row on the right: Buttons[i] is its -, Buttons[i + 1] its +, the value between them.
    private void Stepper(int i, string value, string pressed)
    {
        RectInt minus = Buttons[i].Item2;
        RectInt plus = Buttons[i + 1].Item2;
        Button(minus, ButtonFill, pressed == Buttons[i].Item1);
        Button(plus, ButtonFill, pressed == Buttons[i + 1].Item1);
        ScreenFont.Style sign = new ScreenFont.Style { scale = 2, bold = true, colours = Milk };
        Line(text, (int)(minus.x + minus.width / 2f), minus.y + 7, "-", sign);
        Line(text, (int)(plus.x + plus.width / 2f), plus.y + 7, "+", sign);
        Line(text, (minus.xMax + plus.xMin) / 2, minus.y + 7, value, new ScreenFont.Style { scale = 2, colours = Milk });
    }

    // A key along the foot: its name, and under it its value (the name sits lower when there's no value).
    private void Foot(int i, string name, string value, Color32[] colours, string pressed)
    {
        RectInt b = Buttons[i].Item2;
        Button(b, ButtonFill, pressed == Buttons[i].Item1);
        bool alone = string.IsNullOrEmpty(value);
        int cx = (int)(b.x + b.width / 2f);
        Line(text, cx, b.y + (alone ? 18 : 11), name, new ScreenFont.Style { scale = 1, bold = true, colours = colours });
        if (alone) return;
        Line(text, cx, b.y + 25, value, new ScreenFont.Style { scale = 1, colours = colours == Dim ? Dim : Grey });
    }

    // Rounds a box's corners: each corner pixel takes the colour beside it, outside the box.
    private void Round(int x, int y, int size)
    {
        Vector2Int[] corners = new Vector2Int[]
        {
            new Vector2Int(x, y),
            new Vector2Int(x + size - 1, y),
            new Vector2Int(x, y + size - 1),
            new Vector2Int(x + size - 1, y + size - 1)
        };
        for (int k = 0; k < corners.Length; k++)
        {
            Vector2Int c = corners[k];
            if (c.y < 0 || (uint)c.x > 319u || c.y > 199) continue;
            int at = (199 - c.y) * 320 + c.x;
            int from = at;
            if (c.x == x)
            {
                if (x >= 1) from = (x - 1) + (199 - c.y) * 320;
            }
            else if (c.x < 319)
            {
                from = c.x + 1 + (199 - c.y) * 320;
            }
            px[at] = px[from];
        }
    }

    private int Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (font != null)
        {
            return centred ? font.DrawCentred(px, 320, 200, x, y, line, style) : font.Draw(px, 320, 200, x, y, line, style);
        }
        int scale = style.scale > 1 ? style.scale : 1;
        int w = PixelFont.Measure(line, scale);
        if (centred) x -= w / 2;
        PixelFont.Draw(px, 320, 200, x, y, line, style.colours[0], scale);
        return w;
    }
}
