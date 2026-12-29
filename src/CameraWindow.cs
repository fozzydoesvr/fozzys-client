using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FozzysModChecker
{
    public sealed class MonitorUi : MonoBehaviour
    {
        internal CameraMod Cam;
        public bool Open;
        sealed class View { public string Name; public Action Pick; public Func<bool> On; }
        List<View> views;
        static readonly Color Back = new Color(0.055f, 0.055f, 0.062f, 0.94f), Raised = new Color(0.17f, 0.17f, 0.185f), Dim = new Color(0.66f, 0.66f, 0.7f), Red = new Color32(214, 48, 44, 255);
        const float DockH = 118, DockW = 1330;
        PixelText letters;
        Vector2 mouse, move;
        bool more, thirds, down, held;
        string slider = "", lastMessage = "";
        float scroll, flash, k = 1f, wide, tall, sayUntil;
        Action pending;

        Color Accent { get { return Ui.Accent; } }

        void Build()
        {
            views = new List<View>();
            Action<string, CameraMod.Shot> add = (n, s) => views.Add(new View { Name = n, Pick = () => Cam.Use(s), On = () => Cam.Live && Cam.Mode == s });
            add("FIRST PERSON", CameraMod.Shot.FirstPerson); add("THIRD PERSON", CameraMod.Shot.ThirdPerson); add("FOLLOW", CameraMod.Shot.Follow);
            add("SPECTATE", CameraMod.Shot.Spectate); add("FREECAM", CameraMod.Shot.Free); add("ORBIT", CameraMod.Shot.Orbit); add("DIRECTOR", CameraMod.Shot.Director);
            views.Add(new View { Name = "HAND CAM", Pick = Cam.HandCam, On = () => Cam.Live && Cam.Mode == CameraMod.Shot.Held && !Cam.Flipped });
            views.Add(new View { Name = "SELFIE", Pick = () => { if (!Cam.IsSelfie || !Cam.Live) { if (Cam.IsSelfie) Cam.HandCam(); Cam.Selfie(); } }, On = () => Cam.Live && Cam.IsSelfie });
            views.Add(new View { Name = "GAME VIEW", Pick = Cam.GameView, On = () => !Cam.Live });
        }

        void Update()
        {
            if (views == null) Build();
            if (pending != null) { var p = pending; pending = null; try { p(); } catch (Exception e) { Plugin.Log.LogError("Camera window: " + e); } }
            k = Mathf.Clamp(Mathf.Min(Screen.height / 900f, Screen.width / (DockW + 30)), 0.4f, 3f);
            wide = Screen.width / k; tall = Screen.height / k;
            var m = Mouse.current;
            if (m != null)
            {
                Vector2 now = m.position.ReadValue(); now = new Vector2(now.x / k, (Screen.height - now.y) / k);
                move = now - mouse; mouse = now;
                down = m.leftButton.wasPressedThisFrame; held = m.leftButton.isPressed; scroll = m.scroll.ReadValue().y;
            }
            if (!held) slider = "";
            if (Cam.Message != lastMessage)
            {
                if (Cam.Message.StartsWith("Saved") && Cam.Message.EndsWith("png")) flash = 1f;
                lastMessage = Cam.Message; sayUntil = Time.unscaledTime + 4f;
            }
            flash = Mathf.MoveTowards(flash, 0, Time.unscaledDeltaTime * 3f);
            if (Open) { Cursor.visible = true; Shortcuts(); }
        }

        void Shortcuts()
        {
            var b = Keyboard.current;
            if (b == null) return;
            var digits = new[] { b.digit1Key, b.digit2Key, b.digit3Key, b.digit4Key, b.digit5Key, b.digit6Key, b.digit7Key, b.digit8Key, b.digit9Key, b.digit0Key };
            for (int i = 0; i < digits.Length; i++) if (digits[i].wasPressedThisFrame) views[i].Pick();
            if (b.rKey.wasPressedThisFrame) Cam.ToggleRecording();
            if (b.pKey.wasPressedThisFrame) Cam.Photo();
            if (b.fKey.wasPressedThisFrame) Cam.Flip();
            if (b.gKey.wasPressedThisFrame) Cam.ToggleGreen();
            if (b.tKey.wasPressedThisFrame) Cam.Timer();
            if (b.lKey.wasPressedThisFrame) Cam.ToggleLevel();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || views == null) return;
            var tint = GUI.color;
            if (Cam.Live && Cam.Picture != null)
            {
                if (Plugin.CamTall.Value) { GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = tint; }
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Cam.Picture, Plugin.CamTall.Value ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop, false);
            }
            if (letters == null) letters = new PixelText(Ui.Font);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
            Overlay();
            if (Open) Dock();
            GUI.matrix = old; GUI.color = tint;
        }

        void Overlay()
        {
            var all = new Rect(0, 0, wide, tall);
            if (flash > 0) Fill(all, new Color(1, 1, 1, flash * 0.7f));
            if (thirds && Cam.Live)
                for (int i = 1; i < 3; i++) { Fill(new Rect(wide * i / 3, 0, 1.5f, tall), new Color(1, 1, 1, 0.35f)); Fill(new Rect(0, tall * i / 3, wide, 1.5f), new Color(1, 1, 1, 0.35f)); }
            if (Cam.Counting) Shadowed(all, Cam.Message, 0, Color.white, 60);
            if (Cam.Recording)
            {
                if (Time.unscaledTime % 1f < 0.6f) Fill(new Rect(wide - 122, 25, 14, 14), Red);
                Shadowed(new Rect(wide - 140, 16, 118, 32), Cam.Clock, 1, Color.white, 22);
            }
        }

        void Dock()
        {
            float y = tall - DockH, x = (wide - DockW) / 2;
            Fill(new Rect(0, y, wide, DockH), Back);
            Fill(new Rect(0, y, wide, 3), Ui.Accent);
            bool free = Cam.Live && Cam.Mode == CameraMod.Shot.Free;
            string say = Time.unscaledTime < sayUntil && !Cam.Counting ? Cam.Message : free ? "Fly with WASD, Q and E. Hold Shift to go faster. Drag to look." : "";
            if (say.Length > 0) Shadowed(new Rect(x, y - 36, 800, 28), Clean.Text(say, 70), -1, Color.white, 17);

            float w = DockW / views.Count;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i]; var r = new Rect(x + i * w, y + 8, w, 40); bool on = v.On(), over = r.Contains(mouse) && slider == "";
                Color fill = on ? Ui.Accent : Ui.Button;
                Fill(new Rect(r.x + 3, r.y, r.width - 6, r.height), over ? Color.Lerp(fill, Color.white, 0.16f) : fill);
                Say(new Rect(r.x + 9, r.y, r.width - 18, r.height), v.Name, 12.5f, 0, Color.white);
                if (over && down) pending = v.Pick;
            }

            float z = y + 60; const float h = 44;
            Flat("record", new Rect(x, z, 168, h), Cam.Recording ? "STOP  " + Cam.Clock : "RECORD", false, Cam.ToggleRecording, Red, 19);
            Flat("photo", new Rect(x + 176, z, 92, h), "PHOTO", false, Cam.Photo);
            Flat("timer", new Rect(x + 276, z, 92, h), "3 SEC", Cam.Counting, Cam.Timer);
            Say(new Rect(x + 392, z, 60, h), "Filming", 14, -1, Dim);
            Flat("prev", new Rect(x + 458, z, 34, h), "<", false, () => Cam.Step(-1));
            Say(new Rect(x + 496, z, 156, h), Cam.TargetName, 17, 0, Color.white);
            Flat("next", new Rect(x + 656, z, 34, h), ">", false, () => Cam.Step(1));
            Slide("Zoom", new Rect(x + 716, z, 226, h), Plugin.CamFov.Value, 30, 130, 1, "0", v => Plugin.CamFov.Value = v);
            Slide("Smooth", new Rect(x + 962, z, 226, h), Plugin.CamSmooth.Value, 0, 10, 1, "0", v => Plugin.CamSmooth.Value = Mathf.RoundToInt(v));
            Flat("more", new Rect(x + 1206, z, 78, h), more ? "LESS" : "MORE", more, () => more = !more);
            Flat("close", new Rect(x + 1292, z, 38, h), "X", false, () => Open = false);
            var panel = new Rect(x + DockW - 420, y - 442, 420, 434);
            if (more) More(panel);

            if (mouse.y >= y || more && panel.Contains(mouse) || !Cam.Live) return;
            if (scroll != 0) { int by = scroll > 0 ? -3 : 3; pending = () => Cam.Fov(by); scroll = 0; }
            if (down) slider = "look";
            if (slider == "look" && Cam.Mode == CameraMod.Shot.Free && !down) Cam.Look(move);
        }

        void More(Rect p)
        {
            Fill(p, Back);
            float x = p.x + 18, y = p.y + 12, w = p.width - 36;
            Slide("Side", new Rect(x, y, w, 30), Cam.Offset.x, -6, 6, 0.1f, "0.0", v => Cam.Offset = new Vector3(v, Cam.Offset.y, Cam.Offset.z));
            Slide("Height", new Rect(x, y + 32, w, 30), Cam.Offset.y, -3, 6, 0.1f, "0.0", v => Cam.Offset = new Vector3(Cam.Offset.x, v, Cam.Offset.z));
            Slide("Distance", new Rect(x, y + 64, w, 30), -Cam.Offset.z, -6, 10, 0.1f, "0.0", v => Cam.Offset = new Vector3(Cam.Offset.x, Cam.Offset.y, -v));
            Slide("Orbit", new Rect(x, y + 96, w, 30), Cam.OrbitSpeed, -90, 90, 5, "0", v => Cam.OrbitSpeed = v);
            Slide("Fly speed", new Rect(x, y + 128, w, 30), Cam.FlySpeed, 0.5f, 15, 0.5f, "0.0", v => Cam.FlySpeed = v);
            Slide("Near clip", new Rect(x, y + 160, w, 30), Plugin.CamNear.Value, 0.01f, 3, 0.01f, "0.00", v => Plugin.CamNear.Value = v);
            var all = new object[,]
            {
                { "RESET SPOT", false, (Action)(() => Cam.Offset = CameraMod.HomeOffset) }, { "FLIP", Cam.Flipped, (Action)Cam.Flip }, { "GREEN SCREEN", Cam.GreenScreen, (Action)Cam.ToggleGreen },
                { "GRID LINES", thirds, (Action)(() => thirds = !thirds) }, { "LEVEL", Plugin.CamLevel.Value, (Action)Cam.ToggleLevel }, { "PHONE 9:16", Plugin.CamTall.Value, (Action)Cam.ToggleTall },
                { Plugin.CamHeight.Value >= 1080 ? "1080P" : "720P", false, (Action)Cam.NextQuality }, { Plugin.CamFps.Value + " FPS", false, (Action)Cam.NextFps }, { "MY VIDEOS", false, (Action)Cam.OpenFolder },
                { "VOICE " + CameraMod.VoiceName.ToUpperInvariant(), Plugin.CamVoice.Value > 0, (Action)Cam.NextVoice }
            };
            for (int i = 0; i < 10; i++) Flat("m" + i, new Rect(x + i % 3 * 130, y + 206 + i / 3 * 46, 124, 38), (string)all[i, 0], (bool)all[i, 1], (Action)all[i, 2]);
            Say(new Rect(x, y + 390, w, 24), "Keys 1 to 0 pick a view, R records, P takes a photo", 12, -1, Dim);
        }

        void Flat(string id, Rect r, string s, bool on, Action press, Color? color = null, int size = 14)
        {
            bool over = r.Contains(mouse) && slider == "";
            Color c = color ?? (on ? Ui.Accent : Raised);
            Fill(r, over ? Color.Lerp(c, held ? Color.black : Color.white, 0.14f) : c);
            Say(r, s, size, 0, Color.white);
            if (over && down) pending = press;
        }

        void Slide(string name, Rect r, float value, float min, float max, float step, string format, Action<float> set)
        {
            Say(new Rect(r.x, r.y, 78, r.height), name, 14, -1, Dim);
            Say(new Rect(r.xMax - 42, r.y, 42, r.height), value.ToString(format), 14, 1, Color.white);
            var line = new Rect(r.x + 82, r.y, r.width - 134, r.height);
            if (down && line.Contains(mouse)) slider = name;
            float to = value;
            if (slider == name) to = Mathf.Lerp(min, max, (mouse.x - line.x) / line.width);
            else if (scroll != 0 && slider == "" && line.Contains(mouse)) { to = value + (scroll > 0 ? step : -step); scroll = 0; }
            to = Mathf.Clamp(Mathf.Round(to / step) * step, min, max);
            if (Mathf.Abs(to - value) > step * 0.4f) { set(to); value = to; }
            float part = Mathf.Clamp01((value - min) / (max - min)), mid = r.y + r.height / 2;
            Fill(new Rect(line.x, mid - 2, line.width, 4), new Color(0.3f, 0.3f, 0.33f));
            Fill(new Rect(line.x, mid - 2, line.width * part, 4), Accent);
            Fill(new Rect(line.x + line.width * part - 4, mid - 9, 8, 18), Color.white);
        }

        void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); }
        void Say(Rect r, string s, float size, int side, Color c) { letters.Draw(r, s, size, side, c); }
        void Shadowed(Rect r, string s, int side, Color c, float size = 17)
        {
            letters.Draw(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, size, side, new Color(0, 0, 0, 0.7f));
            letters.Draw(r, s, size, side, c);
        }
#if SELFTEST
        public void TestMore(bool on) { more = on; }
#endif
    }
    sealed class PixelText
    {
        readonly TMP_FontAsset font;
        readonly Texture2D sheet;

        public PixelText(TMP_FontAsset f)
        {
            font = f;
            var all = new System.Text.StringBuilder();
            for (char c = ' '; c < 127; c++) all.Append(c);
            string missing;
            if (f.atlasPopulationMode == AtlasPopulationMode.Dynamic) f.TryAddCharacters(all.ToString(), out missing);
            var atlas = f.atlasTexture;
            var rt = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var before = RenderTexture.active;
            Graphics.Blit(atlas, rt);
            RenderTexture.active = rt;
            sheet = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, true, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear };
            sheet.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            var px = sheet.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)Mathf.Clamp((px[i].a - 128) * 8 + 128, 0, 255));
            sheet.SetPixels32(px);
            sheet.Apply(true);
        }

        TMP_Character Find(char c)
        {
            TMP_Character found;
            return font.characterLookupTable.TryGetValue(c, out found) || font.characterLookupTable.TryGetValue('?', out found) ? found : null;
        }

        public void Draw(Rect r, string s, float size, int side, Color color)
        {
            float width = 0, scale = size / font.faceInfo.pointSize;
            foreach (char c in s) { var ch = Find(c); if (ch != null) width += ch.glyph.metrics.horizontalAdvance; }
            if (width * scale > r.width - 4) scale = (r.width - 4) / width;
            float x = side < 0 ? r.x : side > 0 ? r.xMax - width * scale : r.center.x - width * scale / 2;
            float line = r.center.y + font.faceInfo.capLine * scale / 2;
            GUI.color = color;
            foreach (char c in s)
            {
                var ch = Find(c);
                if (ch == null) continue;
                var m = ch.glyph.metrics; var g = ch.glyph.glyphRect;
                if (g.width > 0)
                    GUI.DrawTextureWithTexCoords(new Rect(x + m.horizontalBearingX * scale, line - m.horizontalBearingY * scale, m.width * scale, m.height * scale), sheet,
                        new Rect((float)g.x / sheet.width, (float)g.y / sheet.height, (float)g.width / sheet.width, (float)g.height / sheet.height), true);
                x += m.horizontalAdvance * scale;
            }
        }
    }
}