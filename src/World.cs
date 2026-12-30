using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FozzysModChecker
{
    public sealed class World
    {
        static readonly string[] LeafObjects =
        {
            "SmallTree_Leaves_Spring", "SmallTree_Leaves_Summer", "SmallTree_Leaves_Fall",
            "SmallTreeNewLeavesSnow", "SmallTreeNewLeavesCherryBlossomBuds", "SmallTreeNewLeavesCherryBlossoms"
        };
        public static readonly string[] LeafNames = { "Spring", "Summer", "Fall", "Winter snow", "Cherry buds", "Cherry blossom" };
        public static readonly string[] Falling = { "Off", "Snow", "Autumn leaves", "Cherry petals", "Green leaves" };

        public int TimeIndex = -1, Leaves = -1, FallingMode;
        public bool? Rain;
        public string LeafStatus = "Game default";
        readonly Dictionary<GameObject, bool> originalLeaves = new Dictionary<GameObject, bool>();
        ParticleSystem particles;
        float nextCheck, leavesAt = -1;

        public World() { SceneManager.sceneLoaded += (s, m) => { if (Leaves >= 0) leavesAt = Time.unscaledTime + 1f; }; }

        static BetterDayNightManager Sky { get { return BetterDayNightManager.instance; } }
        public int TimeCount { get { return Sky == null ? 0 : Math.Min(Sky.dayNightLightmapNames.Length, Sky.timeOfDayRange.Length); } }
        public string TimeName { get { return TimeIndex < 0 ? "Game default" : Clean.Text(Sky.dayNightLightmapNames[TimeIndex], 18); } }

        public void SetTime(int index)
        {
            if (Sky == null) return;
            if (index < 0 || index >= TimeCount) { TimeIndex = -1; Sky.ClearTimeOfDay(true); }
            else { TimeIndex = index; Sky.SetTimeOfDay(index, true); }
        }

        public void CycleTime()
        {
            int i = TimeIndex + 1;
            while (TimeIndex >= 0 && i < TimeCount && Sky.dayNightLightmapNames[i] == Sky.dayNightLightmapNames[TimeIndex]) i++;
            SetTime(i);
        }

        public void CycleRain()
        {
            if (Sky == null) return;
            if (Rain == null) Rain = true; else if (Rain == true) Rain = false; else Rain = null;
            if (Rain == null) Sky.ClearFixedWeather(true); else ApplyRain();
        }

        void ApplyRain() { Sky.SetFixedWeather(Rain.Value ? BetterDayNightManager.WeatherType.Raining : BetterDayNightManager.WeatherType.None, true); }

        public void CycleLeaves() { Leaves = Leaves + 1 >= LeafObjects.Length ? -1 : Leaves + 1; ApplyLeaves(); }

        void ApplyLeaves()
        {
            if (Leaves < 0)
            {
                foreach (var kv in originalLeaves) if (kv.Key != null) kv.Key.SetActive(kv.Value);
                originalLeaves.Clear();
                LeafStatus = "Game default";
                return;
            }
            int trees = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                int kind = Array.IndexOf(LeafObjects, t.name);
                if (kind < 0 || !t.gameObject.scene.IsValid()) continue;
                if (!originalLeaves.ContainsKey(t.gameObject)) originalLeaves[t.gameObject] = t.gameObject.activeSelf;
                t.gameObject.SetActive(kind == Leaves);
                if (kind == Leaves) trees++;
            }
            LeafStatus = LeafNames[Leaves] + (trees == 0 ? " (no trees here)" : "");
        }

        public void CycleFalling()
        {
            FallingMode = (FallingMode + 1) % Falling.Length;
            if (particles == null) particles = MakeParticles();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (FallingMode == 0) return;
            bool snow = FallingMode == 1;
            var main = particles.main;
            main.startSize = snow ? new ParticleSystem.MinMaxCurve(0.02f, 0.05f) : new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
            main.startSpeed = 0f;
            main.gravityModifier = snow ? 0.02f : 0.012f;
            Color a = Color.white, b = new Color(0.85f, 0.93f, 1f);
            if (FallingMode == 2) { a = new Color(0.85f, 0.25f, 0.08f); b = new Color(0.95f, 0.65f, 0.12f); }
            if (FallingMode == 3) { a = new Color(1f, 0.65f, 0.8f); b = new Color(1f, 0.85f, 0.92f); }
            if (FallingMode == 4) { a = new Color(0.25f, 0.6f, 0.15f); b = new Color(0.55f, 0.8f, 0.25f); }
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            var em = particles.emission; em.rateOverTime = snow ? 140f : 28f;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture = snow ? Icons.Dot : Icons.Leaf;
            particles.Play();
        }

        static ParticleSystem MakeParticles()
        {
            var go = new GameObject("FozzyWeather");
            UnityEngine.Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 9f; main.maxParticles = 1400;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(16f, 0.5f, 16f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.4f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(Ui.Shader);
            return ps;
        }

        public void Tick()
        {
            if (particles != null && FallingMode != 0) particles.transform.position = Camera.main.transform.position + Vector3.up * 5f;
            float now = Time.unscaledTime;
            if (leavesAt >= 0 && now >= leavesAt) { leavesAt = -1; if (Leaves >= 0) ApplyLeaves(); }
            if (now < nextCheck || Sky == null) return;
            nextCheck = now + 3f;
            if (TimeIndex >= 0 && (int)Sky.currentSetting != 0) Sky.SetTimeOfDay(TimeIndex, true);
            if (Rain != null && (!Sky.overrideWeather || (Sky.overrideWeatherType == BetterDayNightManager.WeatherType.Raining) != Rain.Value)) ApplyRain();
        }
    }

    public sealed class NameTags
    {
        readonly Dictionary<VRRig, TextMeshPro> tags = new Dictionary<VRRig, TextMeshPro>();
        readonly HashSet<VRRig> used = new HashSet<VRRig>();
        readonly List<VRRig> dead = new List<VRRig>();
        float nextText;

        public void Tick(Lobby lobby)
        {
            used.Clear();
            bool refresh = Time.unscaledTime >= nextText;
            if (refresh) nextText = Time.unscaledTime + 0.5f;
            Vector3 cam = Camera.main.transform.position;
            if (Plugin.NameTags.Value)
                foreach (var t in lobby.Present)
                {
                    if (t.Rig == null || !t.Rig.gameObject.activeInHierarchy) continue;
                    used.Add(t.Rig);
                    TextMeshPro tag;
                    bool made = false;
                    if (!tags.TryGetValue(t.Rig, out tag) || tag == null)
                    {
                        tag = Ui.Text(null, "FozzyTag", 1.1f, new Vector2(3f, 1f), TextAlignmentOptions.Bottom);
                        UnityEngine.Object.DontDestroyOnLoad(tag.gameObject);
                        tags[t.Rig] = tag; made = true;
                    }
                    if (!tag.gameObject.activeSelf) { tag.gameObject.SetActive(true); made = true; }
                    if (refresh || made) Write(tag, t);
                    float s = t.Rig.scaleFactor;
                    Vector3 pos = t.Rig.headMesh.transform.position + Vector3.up * (0.75f * s);
                    tag.transform.position = pos;
                    tag.transform.localScale = Vector3.one * s;
                    if ((pos - cam).sqrMagnitude > 0.001f) tag.transform.rotation = Quaternion.LookRotation(pos - cam);
                }
            dead.Clear();
            foreach (var kv in tags)
            {
                if (kv.Key == null) dead.Add(kv.Key);
                else if (kv.Value != null && !used.Contains(kv.Key) && kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
            }
            foreach (var k in dead) { if (tags[k] != null) UnityEngine.Object.Destroy(tags[k].gameObject); tags.Remove(k); }
        }

        static void Write(TextMeshPro tag, Tracked t)
        {
            bool sure;
            Brand brand = Logos.For(t.Data.Platform, t.Target, out sure);
            tag.text = Label(t, brand, sure);
            var old = tag.transform.Find("Logo");
            if (brand == Brand.None) { if (old != null) old.gameObject.SetActive(false); return; }
            var logo = old != null ? old.GetComponent<MeshRenderer>() : Ui.Quad(tag.transform, "Logo", 1f, null, 12);
            tag.ForceMeshUpdate();
            var info = tag.textInfo;
            bool fits = info.linkCount > 0;
            logo.gameObject.SetActive(fits);
            if (!fits) return;
            var link = info.linkInfo[0];
            var a = info.characterInfo[link.linkTextfirstCharacterIndex];
            var b = info.characterInfo[link.linkTextfirstCharacterIndex + link.linkTextLength - 1];
            float tall = a.topRight.y - a.bottomLeft.y;
            logo.transform.localPosition = new Vector3((a.bottomLeft.x + b.topRight.x) / 2f, a.bottomLeft.y + tall / 2f, 0f);
            logo.transform.localScale = Vector3.one * (tall * 1.6f);
            logo.sharedMaterial.mainTexture = Logos.Get(brand);
            logo.sharedMaterial.color = Logos.Tint(brand);
        }

        static string Label(Tracked t, Brand brand, bool sure)
        {
            var d = t.Data;
            string fps = d.Fps >= 70 ? "#26E05A" : d.Fps >= 45 ? "#FFD23C" : "#FF3B4E";
            string plat = brand == Brand.None ? " <color=#C8C8C8>" + d.Platform + "</color>" : "<link=logo><color=#00000000>MM</color></link>" + (sure ? "" : "?");
            string s = Clean.Text(d.Name, 14) + "\n<size=75%><color=" + fps + ">" + d.Fps + " FPS</color>" + (d.Hertz > 0 || t.Target > 0 && !d.Platform.StartsWith("Steam") ? "  " + (d.Platform.StartsWith("Steam") || t.Target <= 0 ? d.Hertz : t.Target) + " Hz" : "") + " " + plat + "</size>";
            if (d.Detections.Count > 0)
                s = "<size=70%><color=" + Ui.Hex(Ui.SeverityColor(t.Worst)) + ">" + ((Severity)t.Worst).ToString().ToUpperInvariant() + "</color></size>\n" + s;
            return s;
        }
    }

    public sealed class ScanGun
    {
        readonly Checker owner;
        readonly LineRenderer line;
        readonly TextMeshPro label;
        readonly MeshRenderer ring;
        bool wasTrigger;

        public ScanGun(Checker c)
        {
            owner = c;
            var go = new GameObject("FozzyGun");
            UnityEngine.Object.DontDestroyOnLoad(go);
            line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = new Material(Ui.Shader);
            line.startWidth = 0.012f; line.endWidth = 0.006f; line.positionCount = 2; line.useWorldSpace = true;
            label = Ui.Text(go.transform, "GunLabel", 0.7f, new Vector2(2f, 0.4f), TextAlignmentOptions.Bottom);
            ring = Ui.Quad(go.transform, "Circle", 1f, Icons.Ring, 13);
            go.SetActive(false);
        }

        public void Tick()
        {
            var input = ControllerInputPoller.instance;
            bool on = Plugin.Gun.Value && !owner.Cam.HeldRight && input.rightControllerGripFloat > 0.5f;
            if (line.gameObject.activeSelf != on) line.gameObject.SetActive(on);
            bool trigger = input.rightControllerIndexFloat > 0.5f;
            if (!on) { wasTrigger = trigger; return; }

            var player = GorillaLocomotion.GTPlayer.Instance;
            Transform hand = player.GetControllerTransform(false);
            Vector3 from = hand.position, dir = hand.rotation * Quaternion.Euler(Plugin.GunPitch.Value, 0, 0) * Vector3.forward;
            RaycastHit wall;
            float max = Physics.Raycast(from, dir, out wall, 120f, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) ? wall.distance : 120f;

            Tracked best = null; float bestAlong = max + 0.3f;
            foreach (var t in owner.Lobby.Present)
            {
                if (t.Rig == null || !t.Rig.gameObject.activeInHierarchy) continue;
                Vector3 to = t.Rig.headMesh.transform.position - Vector3.up * (0.15f * t.Rig.scaleFactor) - from;
                float along = Vector3.Dot(to, dir);
                if (along < 0.2f || along > bestAlong) continue;
                if ((to - dir * along).magnitude < 0.35f * t.Rig.scaleFactor + along * 0.015f) { best = t; bestAlong = along; }
            }
            Vector3 end = from + dir * (best != null ? bestAlong : max);
            Color c = best == null ? Ui.Panel : best.Data.Detections.Count == 0 ? Ui.Green : Ui.SeverityColor(best.Worst);
            line.startColor = line.endColor = c;
            line.SetPosition(0, from); line.SetPosition(1, end);
            Vector3 eye = Camera.main.transform.position;
            ring.transform.localScale = Vector3.one * (0.12f + Vector3.Distance(eye, end) * 0.035f) * (trigger ? 0.75f : 1f);
            ring.transform.position = Vector3.MoveTowards(end, eye, 0.05f);
            if ((end - eye).sqrMagnitude > 0.001f) ring.transform.rotation = Quaternion.LookRotation(end - eye);
            ring.sharedMaterial.color = c;
            label.gameObject.SetActive(best != null);
            if (best != null)
            {
                label.text = Clean.Text(best.Data.Name, 14);
                Vector3 cam = Camera.main.transform.position;
                label.transform.position = end + Vector3.up * 0.45f;
                label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam);
            }
            if (trigger && !wasTrigger && best != null)
            {
                owner.Pages.OpenPlayer(best);
                GorillaTagger.Instance.StartVibration(false, 0.4f, 0.08f);
            }
            wasTrigger = trigger;
        }
    }

    public sealed class Toast
    {
        struct Item { public string Text; public Color Color; }
        readonly Queue<Item> queue = new Queue<Item>();
        readonly TextMeshPro text;
        float until;

        public Toast()
        {
            text = Ui.Text(null, "FozzyToast", 0.45f, new Vector2(1.2f, 0.3f), TextAlignmentOptions.Center);
            UnityEngine.Object.DontDestroyOnLoad(text.gameObject);
            text.gameObject.SetActive(false);
        }

        public void Show(string s, Color c) { if (queue.Count < 5) queue.Enqueue(new Item { Text = s, Color = c }); }

        public void Tick()
        {
            float now = Time.unscaledTime;
            if (now >= until)
            {
                if (queue.Count == 0) { if (text.gameObject.activeSelf) text.gameObject.SetActive(false); return; }
                var i = queue.Dequeue();
                text.text = i.Text; text.color = i.Color; until = now + 3f;
                text.gameObject.SetActive(true);
            }
            var cam = Camera.main.transform;
            text.transform.position = cam.position + cam.forward * 0.9f - cam.up * 0.28f;
            text.transform.rotation = cam.rotation;
        }
    }
}
