using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FozzysModChecker
{
    public sealed class Signs
    {
        sealed class Painted { public Renderer Sign; public Material[] Before, After; public int Fights; }
        const string Room = "Environment Objects/LocalObjects_Prefab/TreeRoom";
        readonly List<Painted> signs = new List<Painted>();
        readonly HashSet<Renderer> known = new HashSet<Renderer>();
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<Painted> contested = new List<Painted>();
        readonly Material paint;
        Transform room;
        TextMeshPro title, body;
        float nextCheck, nextSearch;
        int searches = 4;
        bool painted;
        readonly List<GameObject> panels = new List<GameObject>();

        void Panels(bool on)
        {
            if (panels.Count == 0 && on)
            {
                var go = GameObject.Find(Room);
                if (go == null) return;
                Panel(go.transform.Find("HeadOutside") ?? go.transform.Find("COCBodyText_TitleData"), new Rect(-13f, 4f, 213.5f, 212.5f), -0.8f);
                Panel(go.transform.Find("motdBodyText"), new Rect(-13f, -3.2f, 320.3f, 130.7f), 0.3f);
            }
            foreach (var p in panels) if (p != null && p.activeSelf != on) p.SetActive(on);
            panels.RemoveAll(p => p == null);
        }

        void Panel(Transform text, Rect area, float behind)
        {
            if (text == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "FozzyBoardPanel";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(text.parent, false);
            t.localRotation = text.localRotation;
            t.localScale = Vector3.Scale(text.localScale, new Vector3(area.width, area.height, 1f));
            t.position = text.TransformPoint(new Vector3(area.center.x, area.center.y, behind));
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            panels.Add(go);
        }

        public int Count { get { return signs.Count; } }
        public Transform Board { get { return body == null ? null : body.transform; } }

        public Signs()
        {
            paint = new Material(Ui.Solid) { name = "FozzySign" };
            SceneManager.sceneLoaded += (s, m) => { searches = 2; nextSearch = Time.unscaledTime + 1f; };
        }

        public void Tick()
        {
            paint.color = Ui.Panel;
            if (painted)
                foreach (var s in contested)
                    if (s.Sign != null && s.Sign.sharedMaterial != s.After[0]) s.Sign.sharedMaterials = s.After;
            TickInvite();
            float now = Time.unscaledTime;
            if (now < nextCheck) return;
            nextCheck = now + 0.5f;
            if (searches > 0 && now >= nextSearch) { searches--; nextSearch = now + 4f; Search(); }
            if (Plugin.PurpleSigns.Value) Paint(); else if (painted) Unpaint();
            Panels(Plugin.PurpleSigns.Value);
            if (Plugin.UpdateBoard.Value) ShowBoard(); else HideBoard();
        }

        static bool IsScreen(string n)
        {
            return n == "monitorScreen" || n.StartsWith("wallmonitorscreen") || n.StartsWith("motdscreen") || n.EndsWith("SetKiosk_Screen") || n == "BuilderFactory_ScoreboardSign";
        }

        void Search()
        {
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (known.Contains(r)) continue;
                string top = r.transform.root.name;
                if (top != "Environment Objects" && top != "Networking Scripts") continue;
                var before = r.sharedMaterials;
                Material[] after = null;
                bool screen = IsScreen(r.name);
                for (int i = 0; i < before.Length; i++)
                    if (screen || before[i] != null && (before[i].name == "screen" || before[i].name == "GorillaTag/UberShader"))
                    {
                        if (after == null) after = (Material[])before.Clone();
                        after[i] = paint;
                    }
                if (after == null) continue;
                known.Add(r);
                signs.Add(new Painted { Sign = r, Before = before, After = after });
            }
        }

        void Paint()
        {
            painted = true;
            for (int i = signs.Count - 1; i >= 0; i--)
            {
                var s = signs[i];
                if (s.Sign == null) { known.Remove(s.Sign); signs.RemoveAt(i); continue; }
                var now = s.Sign.sharedMaterials;
                bool same = now.Length == s.After.Length;
                for (int k = 0; same && k < now.Length; k++) same = now[k] == s.After[k];
                if (!same) { s.Sign.sharedMaterials = s.After; if (++s.Fights == 2) contested.Add(s); }
            }
        }

        void Unpaint()
        {
            painted = false;
            foreach (var s in signs) if (s.Sign != null) s.Sign.sharedMaterials = s.Before;
        }

        static string Online { get { return Checker.Instance == null ? "" : Checker.Instance.Counter.Line; } }

        void ShowBoard()
        {
            if (room == null)
            {
                var go = GameObject.Find(Room);
                if (go == null) return;
                room = go.transform;
            }
            TextMeshPro oldTitle = null, oldBody = null;
            for (int i = 0; i < room.childCount; i++)
            {
                var c = room.GetChild(i);
                bool isTitle = c.name.StartsWith("CodeOfConductHeadingText") || c.name.StartsWith("WelcomeToGoril"), isBody = c.name.StartsWith("COCBodyText") || c.name == "HeadOutside";
                if (!isTitle && !isBody || !c.gameObject.activeSelf) continue;
                var text = c.GetComponent<TextMeshPro>();
                if (text == null) continue;
                if (isTitle && (oldTitle == null || c.position.y > oldTitle.transform.position.y)) oldTitle = text;
                if (isBody && (oldBody == null || c.position.y > oldBody.transform.position.y)) oldBody = text;
                if (text.renderer.enabled) { text.renderer.enabled = false; if (!hidden.Contains(text.renderer)) hidden.Add(text.renderer); }
            }
            if (body == null)
            {
                if (oldTitle == null || oldBody == null) return;
                title = Copy(oldTitle, "FozzyBoardTitle");
                body = Copy(oldBody, "FozzyBoardText");
                title.alignment = TextAlignmentOptions.Top;
                title.textWrappingMode = TextWrappingModes.NoWrap;
                title.text = "fozzys mod checker";
                body.alignment = TextAlignmentOptions.Top;
            }
            if (oldTitle != null) title.transform.position = oldTitle.transform.position - oldTitle.transform.forward * 0.012f;
            if (oldBody != null) body.transform.position = oldBody.transform.position - oldBody.transform.forward * 0.012f;
            PlaceInvite();
            string say = "Thank you for using fozzys mod checker!" + (Online.Length > 0 ? "\n\n<size=125%>" + Online + "</size>" : "") + "\n\nIf you want to support me, you can support me by joining the Discord."
                + "\n\n" + Clean.Text(Plugin.Invite, 40) + "\n\nWe are not liable for any of your bans. If you get banned with this, it's your fault.";
            if (body.text != say) body.text = say;
            if (!title.gameObject.activeSelf) { title.gameObject.SetActive(true); body.gameObject.SetActive(true); }
        }

        const float InviteW = 0.26f, InviteH = 0.13f, InviteDepth = 0.02f;
        Block invite;
        TextMeshPro inviteText;
        Vector3 inviteHome;
        float invitePush;
        readonly bool[] inviteReady = new bool[2];
#if SELFTEST
        public Vector3? TestTip;
        public Transform Invite { get { return invite == null ? null : invite.T; } }
#endif

        void PlaceInvite()
        {
            if (invite == null || invite.T == null)
            {
                invite = Ui.Themed(null, "FozzyBoardDiscord", InviteW, InviteH, InviteDepth, 0.014f, Ui.Tone.Accent);
                UnityEngine.Object.DontDestroyOnLoad(invite.T.gameObject);
                inviteText = Ui.Text(invite.T, "Text", 0.4f, new Vector2(InviteW - 0.03f, InviteH - 0.03f), TextAlignmentOptions.Center);
                inviteText.transform.localPosition = new Vector3(0, 0, -0.002f);
            }
            var b = body.transform;
            inviteHome = b.TransformPoint(new Vector3(200.5f, 110f, 0f)) + b.right * (InviteW / 2 + 0.115f) - b.forward * 0.05f;
            invite.T.rotation = b.rotation;
        }

        void TickInvite()
        {
            if (invite == null || invite.T == null) return;
            bool show = body != null && body.gameObject.activeInHierarchy;
            if (invite.T.gameObject.activeSelf != show) invite.T.gameObject.SetActive(show);
            if (!show) return;
            Ui.Fit(inviteText, Plugin.JustOpened ? "OPENED ON\nYOUR PC" : "JOIN THE\nDISCORD", 0.4f);
            invitePush = Mathf.MoveTowards(invitePush, 0f, Time.unscaledDeltaTime * 4f);
            invite.T.position = inviteHome + invite.T.forward * (invitePush * 0.012f);
            var tagger = GorillaTagger.Instance;
            for (int hand = 0; hand < 2; hand++)
            {
                Vector3 tip = (hand == 0 ? tagger.leftHandTriggerCollider : tagger.rightHandTriggerCollider).transform.position;
#if SELFTEST
                if (hand == 1 && TestTip.HasValue) tip = TestTip.Value;
#endif
                Vector3 p = invite.T.InverseTransformPoint(tip);
                bool inside = p.z > -0.03f && p.z < 0.06f && Mathf.Abs(p.x) < InviteW / 2 && Mathf.Abs(p.y) < InviteH / 2;
                if (!inside) { inviteReady[hand] = true; continue; }
                if (!inviteReady[hand]) continue;
                inviteReady[hand] = false; invitePush = 1f;
                Checker.Instance.View.Click.Play("buttonpress", hand == 0);
                tagger.StartVibration(hand == 0, 0.35f, 0.05f);
                Plugin.OpenInvite();
            }
        }

        static TextMeshPro Copy(TextMeshPro from, string name)
        {
            var t = Ui.Text(from.transform.parent, name, from.fontSize, from.rectTransform.rect.size, TextAlignmentOptions.Center);
            t.rectTransform.pivot = from.rectTransform.pivot;
            t.transform.localPosition = from.transform.localPosition;
            t.transform.localRotation = from.transform.localRotation;
            t.transform.localScale = from.transform.localScale;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.enableAutoSizing = true; t.fontSizeMin = 20; t.fontSizeMax = from.fontSize * 1.6f;
            t.sortingOrder = 0;
            return t;
        }

        void HideBoard()
        {
            if (body == null || !body.gameObject.activeSelf) return;
            title.gameObject.SetActive(false); body.gameObject.SetActive(false);
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
        }
    }
}