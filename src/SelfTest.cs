#if SELFTEST
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;

namespace FozzysModChecker
{
    static class SelfTest
    {
        static string dir; public static Transform Hand;
        static Camera eye; static RenderTexture rt;

        static Tracked Fake(string name, VRRig rig, params string[] keys)
        {
            var t = new Tracked { Rig = rig, AskedDate = true };
            t.Data.Name = name; t.Data.UserId = "TEST" + name; t.Data.Platform = "Steam"; t.Data.Fps = 90; t.Data.Created = new DateTime(2023, 3, 14); t.Data.TopSpeed = 9.4f; t.Data.TopReach = 0.81f;
            var s = new Signatures();
            foreach (var k in keys) t.Data.Detections.Add(s.MatchKey(k));
            return t;
        }

        static IEnumerator Shot(Transform at, string name, float yaw, float pitch, float dist, Vector3 offset)
        {
            yield return null; yield return null;
            for (int i = 0; i < 2; i++)
            {
                Vector3 c = at.TransformPoint(offset);
                eye.transform.rotation = at.rotation * Quaternion.Euler(pitch, yaw, 0);
                eye.transform.position = c - eye.transform.forward * dist * at.lossyScale.x;
                eye.enabled = true;
                yield return new WaitForEndOfFrame();
            }
            eye.enabled = false;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), ImageConversion.EncodeToPNG(t));
            UnityEngine.Object.Destroy(t);
        }

        static IEnumerator Frames(Checker c, string name)
        {
            yield return new WaitForSeconds(0.6f);
            c.Cost.Clear();
            var ms = new System.Collections.Generic.List<float>(); float end = Time.realtimeSinceStartup + 3.5f;
            while (Time.realtimeSinceStartup < end) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
            float sum = 0; foreach (var m in ms) sum += m; ms.Sort();
            var parts = new System.Text.StringBuilder(); foreach (var k in c.Cost) parts.Append(k.Key).Append(" ").Append((k.Value / ms.Count).ToString("0.000")).Append("  ");
            Plugin.Log.LogInfo("PERF " + name + ": " + ms.Count + " frames, average " + (sum / ms.Count).ToString("0.00") + " ms, slowest 5% " + ms[(int)(ms.Count * 0.95f)].ToString("0.00") + " ms, worst " + ms[ms.Count - 1].ToString("0.0") + " | " + parts);
        }

        static IEnumerator Perf(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            for (int n = 0; n < 40 && !c.Cam.Shown; n++) yield return new WaitForSeconds(0.1f);
            if (!c.Cam.Shown) c.Cam.Show();
            var cam = GameObject.Find("FozzyCameraView").GetComponent<Camera>();
            c.Cam.TestIgnoreView = true; yield return new WaitForSeconds(0.5f); log.LogInfo("PERF preview size " + cam.targetTexture.width + "x" + cam.targetTexture.height);
            c.Cam.Photo(); yield return new WaitForSeconds(1.2f); log.LogInfo("PERF photo " + c.Cam.Message);
            c.Cam.StartTest(); yield return new WaitForSeconds(2f); log.LogInfo("PERF recording size " + cam.targetTexture.width + "x" + cam.targetTexture.height); c.Cam.StopRecording(0); yield return new WaitForSeconds(2.5f);
            log.LogInfo("PERF video " + c.Cam.Message + ", size after " + cam.targetTexture.width + "x" + cam.targetTexture.height);
            c.Cam.TestOld = false; c.Cam.TestIgnoreView = false; c.Cam.Toggle();
            var hm = Camera.main.transform; Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up));
            rt = new RenderTexture(1000, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 80; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask;
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            Hand = new GameObject("TestHand").transform; Hand.position = hm.position + level * new Vector3(-0.20f, -0.22f, 0.45f); Hand.rotation = level;
            GorillaTagger.Instance.offlineVRRig.leftHand.overrideTarget = Hand;
            c.View.Show(true); c.Pages.TestGo("Settings");
            var hd = new GameObject("TestHead2").transform; hd.SetPositionAndRotation(hm.position, level);
            foreach (var pose in new[] { new Vector4(0, 0, 0, 1), new Vector4(35, 8, 0, 2), new Vector4(-30, 0, 12, 3), new Vector4(0, 0, 90, 4) })
            {
                Hand.rotation = level * Quaternion.Euler(pose.x, pose.y, pose.z); yield return new WaitForSeconds(0.5f);
                log.LogInfo("PERF hand " + pose + " menu leans " + Vector3.Angle(c.View.Root.transform.up, Vector3.up).ToString("0") + " degrees");
                yield return Shot(hd, "h" + (int)pose.w, 0, 14, 0f, Vector3.zero);
            }
            c.View.Show(false);
            if (c.Signs.Board != null) { eye.fieldOfView = 60; yield return Shot(c.Signs.Board, "p0-board", 0, 0, 1.7f / c.Signs.Board.lossyScale.x, Vector3.up * 130); }
            var motd = GameObject.Find("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText").transform;
            yield return Shot(motd, "p1-motd", 0, 0, 1.7f / motd.lossyScale.x, new Vector3(155, 60, 0));
            Plugin.PurpleSigns.Value = false; yield return new WaitForSeconds(0.8f); yield return Shot(motd, "p2-off", 0, 0, 1.7f / motd.lossyScale.x, new Vector3(155, 60, 0)); Plugin.PurpleSigns.Value = true; yield return new WaitForSeconds(0.8f);
            c.View.Show(true); Hand.rotation = level; eye.fieldOfView = 62; yield return new WaitForSeconds(0.5f); yield return Shot(hd, "send", -4, 20, 0f, Vector3.zero);
            log.LogInfo("PERF done");
        }

        static void HideOthers()
        {
            foreach (var x in UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string text = x is TMPro.TMP_Text ? ((TMPro.TMP_Text)x).text : x.GetType().Name == "Text" ? (string)x.GetType().GetProperty("text").GetValue(x) : null;
                if (text != null && text.Contains("WASD Fly")) { var cv = x.GetComponentInParent<Canvas>(); (cv != null ? cv.gameObject : x.gameObject).SetActive(false); }
            }
        }

        static IEnumerator Snap(string name) { yield return new WaitForSecondsRealtime(1f); File.WriteAllText(Path.Combine(dir, "snap.txt"), name); yield return new WaitForSecondsRealtime(0.9f); }

        static Tracked MoveTest(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            VRRig rig = null; Tracked last = null;
            foreach (var r in Resources.FindObjectsOfTypeAll<VRRig>()) if (!r.isOfflineVRRig && r.gameObject.scene.IsValid()) { rig = r; break; }
            if (rig == null) { log.LogInfo("LOOK moves: no rig"); return null; }
            var add = HarmonyLib.AccessTools.Method(typeof(VRRig), "AddVelocityToQueue");
            var asleep = new System.Collections.Generic.List<Transform>();
            for (var p = rig.transform; p != null; p = p.parent) if (!p.gameObject.activeSelf) { asleep.Add(p); p.gameObject.SetActive(true); }
            Lobby.TestCap = 6.5f; double clock = 1000;
            foreach (var kind in new[] { "normal", "wall climber", "speed boost", "pull mod" })
            {
                var t = Fake(kind.ToUpper(), rig); var rnd = new System.Random(5); float dt = 0.01f, tick = 0, bend = 0.6f, end = -0.2f; bool down = false; int hand = 0;
                Vector3 pos = new Vector3(0, 400, 0), vel = Vector3.zero, push = Vector3.zero; float[] arm = { 0.3f, 0.3f }; float top = kind == "speed boost" ? 8f : 6.5f; bool wall = kind == "wall climber"; int sent = 0;
                for (int i = 0; i < 6000; i++)
                {
                    Vector3 dir = new Vector3(Mathf.Cos(bend), 0, Mathf.Sin(bend));
                    if (!down)
                    {
                        vel += Vector3.down * 9.81f * dt; pos += vel * dt;
                        if (wall ? vel.y < -1f : vel.y < 0 && pos.y < 400) { down = true; hand = 1 - hand; bend += wall ? 3f : (float)rnd.NextDouble() - 0.5f; dir = new Vector3(Mathf.Cos(bend), 0, Mathf.Sin(bend)); float s = 6.5f + 3f * (float)rnd.NextDouble(); push = dir * s * (wall ? 0.6f : 1f) + Vector3.up * (wall ? 4.5f : 2.2f); arm[hand] = 0.45f; end = -0.1f - 0.3f * (float)rnd.NextDouble(); }
                    }
                    else
                    {
                        pos += push * dt; arm[hand] -= new Vector3(push.x, 0, push.z).magnitude * dt;
                        if (arm[hand] <= end) { down = false; vel = push * 1.1f; if (vel.magnitude > top) vel = vel.normalized * top; if (kind == "pull mod") pos += dir * 0.5f; }
                    }
                    for (int h = 0; h < 2; h++) if (!down || h != hand) arm[h] = Mathf.MoveTowards(arm[h], 0.35f, 2.5f * dt);
                    tick += dt; if (tick < 0.0999f) continue; tick = 0; clock += 0.1; sent++;
                    rig.syncRotation = Quaternion.identity; rig.syncPos = pos; rig.leftHand.syncPos = dir * arm[0] + Vector3.down * 0.4f; rig.rightHand.syncPos = dir * arm[1] + Vector3.down * 0.4f;
                    add.Invoke(rig, new object[] { pos, clock }); c.Lobby.WatchMoves(t, Time.unscaledTime);
                }
                var names = new System.Collections.Generic.List<string>(); foreach (var d in t.Data.Detections) names.Add(d.Name + " - " + d.Reason);
                log.LogInfo("LOOK moves " + kind + ": size " + rig.scaleFactor.ToString("0.00") + " sent " + sent + " pushes " + t.Moves.Launches + " pulls " + t.Moves.Pulls + " -> " + (names.Count == 0 ? "nothing named" : string.Join(" | ", names.ToArray())));
                if (last == null) last = t; else foreach (var d in t.Data.Detections) last.Data.Detections.Add(d);
                clock += 30;
            }
            BypassTest(c, log, rig, add);
            Lobby.TestCap = 0; foreach (var p in asleep) p.gameObject.SetActive(false);
            return last;
        }

        static IEnumerator DetectorTest(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            yield return Flat(c);
            var hm = Camera.main.transform; Plugin.MenuHold.Value = Plugin.HoldFloat; var l = c.Lobby; l.History.Clear(); string before = Plugin.DetectorsOff.Value;
            rt = new RenderTexture(900, 1100, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 50; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask;
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            Hand = new GameObject("TestHand").transform; Hand.position = hm.position + hm.forward * 0.45f; Hand.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up));
            var me = GorillaTagger.Instance.offlineVRRig; var t = Fake("BANANABOB", me); l.SetDetectors(""); l.Present.Add(t);
            var s = new Signatures(); l.Report(t, s.MatchKey("iisStupidMenu")); l.Report(t, s.MatchKey("iisStupidMenu")); l.Report(t, Signatures.Odd("Speed Boost", "Keeps pushing off at about 8.2 m/s. The game stops this player at 6.5. Seen over 41 pushes. Read from movement, so watch them before you report")); l.Report(t, s.MatchKey("GrateVersion"));
            var traffic = new TrafficReader(); traffic.Command("platformSpawn"); var got = new System.Collections.Generic.List<Detection>(); traffic.Second(got); foreach (var d in got) l.Report(t, d);
            log.LogInfo("LOOK detectors: found " + t.Data.Detections.Count + " history " + l.History.Count + " verdict " + Watch.Verdict(t.Data.Detections));
            l.SetDetectors(Watch.Flip("Speed Boost")); int left = t.Data.Detections.Count; l.Report(t, Signatures.Odd("Speed Boost", "x")); log.LogInfo("LOOK speed boost off: left " + left + " after new report " + t.Data.Detections.Count + " saved [" + Plugin.DetectorsOff.Value + "]");
            l.SetDetectors(Watch.FlipAll()); log.LogInfo("LOOK all on again: off " + Watch.OffCount); l.SetDetectors(Watch.FlipAll()); l.Report(t, s.MatchKey("iisStupidMenu")); log.LogInfo("LOOK all off: found " + t.Data.Detections.Count); l.SetDetectors("");
            foreach (var r in l.History) t.Data.Detections.Add(r.Found);
            c.View.Show(true); int shot = 1;
            var hook = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(MonkeAgent), "SendReport")); log.LogInfo("LOOK detectors: game check hook " + (hook != null && hook.Postfixes.Count > 0));
            l.GameReport("creating rigs for someone else", t.Data.UserId); l.GameReport("creating rigs for someone else", "nobody"); log.LogInfo("LOOK detectors: game check found " + t.Data.Detections.Exists(x => x.Name == "Fake player bodies"));
            Func<object[], ExitGames.Client.Photon.Hashtable> bag = kv => { var h = new ExitGames.Client.Photon.Hashtable(); for (int i = 0; i < kv.Length; i += 2) h[kv[i]] = kv[i + 1]; return h; };
            Func<int, string> found2 = actor => { var o = new System.Collections.Generic.List<Detection>(); l.TestTraffic(actor).Tamper.Second(o); return string.Join(", ", o.ConvertAll(x => x.Name).ToArray()); };
            l.Changed(901, 901, bag(new object[] { "genesis", 1, "didTutorial", true })); log.LogInfo("LOOK tamper fair: [" + found2(901) + "]");
            l.Changed(902, 902, bag(new object[] { "genesis", null, "void", null })); log.LogInfo("LOOK tamper bypass: [" + found2(902) + "]");
            l.Changed(903, 904, bag(new object[] { "genesis", 1 })); log.LogInfo("LOOK tamper framer: [" + found2(903) + "] victim [" + found2(904) + "] victim blamed " + l.TestTold(904, "genesis"));
            l.Changed(905, 901, bag(new object[] { "genesis", null })); log.LogInfo("LOOK tamper eraser: [" + found2(905) + "] still remembered " + l.TestTold(901, "genesis"));
            l.Changed(904, 904, bag(new object[] { "genesis", null })); log.LogInfo("LOOK tamper victim cleaning up: [" + found2(904) + "]");
            foreach (string g in new[] { "Movement", "Bypass and tampering" }) { c.Pages.TestGroup(g); yield return new WaitForSeconds(0.6f); yield return Shot(c.View.Root.transform, "s7-0" + g.Replace(" ", ""), 0, 0, 0.42f, Vector3.zero); }
            foreach (string page in new[] { "Settings", "Detectors", "Lobby log", "History" }) { c.Pages.TestGo(page); yield return new WaitForSeconds(0.6f); yield return Shot(c.View.Root.transform, "s7-" + shot++ + page.Replace(" ", ""), 0, 0, 0.42f, Vector3.zero); }
            c.Pages.TestOpen(l.History.Find(x => x.Found.Name == "Speed Boost")); yield return new WaitForSeconds(0.6f); yield return Shot(c.View.Root.transform, "s7-5details", 0, 0, 0.42f, Vector3.zero);
            c.Pages.OpenPlayer(t); yield return new WaitForSeconds(0.6f); yield return Shot(c.View.Root.transform, "s7-6player", 0, 0, 0.6f, Vector3.right * 0.1f);
            l.SetDetectors(before); l.Present.Clear(); l.History.Clear();
        }

        static void BypassTest(Checker c, BepInEx.Logging.ManualLogSource log, VRRig rig, System.Reflection.MethodInfo add)
        {
            double clock = 90000; Vector3 home = VRRig.LocalRig.transform.position;
            Action<Tracked, Vector3> send = (t, p) =>
            {
                clock += 0.1; rig.syncRotation = Quaternion.identity; rig.syncPos = p; rig.leftHand.syncPos = new Vector3(0.3f, -0.3f, 0.2f); rig.rightHand.syncPos = new Vector3(-0.3f, -0.3f, 0.2f);
                add.Invoke(rig, new object[] { p, clock }); add.Invoke(rig, new object[] { p, clock + 0.00001 }); add.Invoke(rig, new object[] { p, clock + 0.00002 }); c.Lobby.WatchMoves(t, Time.unscaledTime);
            };
            Action<Tracked, string> say = (t, kind) =>
            {
                var names = new System.Collections.Generic.List<string>(); foreach (var d in t.Data.Detections) names.Add(d.Name + " - " + d.Reason);
                log.LogInfo("LOOK bypass " + kind + ": arcs " + t.Hiding.Arcs + " -> " + (names.Count == 0 ? "nothing named" : string.Join(" | ", names.ToArray()))); clock += 500;
            };
            var player = GorillaLocomotion.GTPlayer.Instance; Vector3 high = home; RaycastHit floor;
            for (int k = 0; k < 400; k++)
            {
                var from = home + new Vector3((k % 20 - 10) * 5, 90, (k / 20 - 10) * 5);
                if (Physics.Raycast(from, Vector3.down, out floor, 200, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) && floor.distance < 100) { high = from; high.y = floor.point.y + 60; break; }
            }
            foreach (float pull in new[] { 9.81f, 3.5f })
            {
                var t = Fake("GRAVITY" + pull, rig);
                for (int j = 0; j < 40; j++)
                {
                    float up = pull * 0.6f, side = j % 2 == 0 ? 4 : -4; float x = j % 2 == 0 ? 0 : 4.8f;
                    for (int i = 0; i < 12; i++) { float s = i * 0.1f; send(t, high + new Vector3(x + side * s, up * s - pull * s * s / 2, 0)); }
                }
                say(t, "gravity " + pull);
            }
            var tele = Fake("TELEPORTER", rig);
            for (int j = 0; j < 6; j++) for (int i = 0; i < 12; i++) send(tele, home + new Vector3(j * 15, 60 + j, i * 0.02f));
            say(tele, "teleporter");
            foreach (string kind in new[] { "noclip", "walks round walls" })
            {
                var t = Fake(kind.ToUpper(), rig); int met = 0;
                for (int row = 0; row < 12; row++)
                {
                    float a = row * 30 * Mathf.Deg2Rad; Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    for (float d = 0; d < 30; d += 0.8f)
                    {
                        Vector3 p = home + dir * d;
                        if (kind != "noclip" && Physics.Linecast(p, p + dir * 1.3f, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)) { met++; break; }
                        send(t, p);
                    }
                    clock += 1;
                }
                say(t, kind + " (stopped by " + met + " walls)");
            }
            var wiped = Fake("WIPER", rig); wiped.Data.Actor = 77;
            c.Lobby.ReadInfo(77, new ExitGames.Client.Photon.Hashtable { { "com.kova.menu", true }, { "didTutorial", true } });
            c.Lobby.ReadInfo(77, new ExitGames.Client.Photon.Hashtable { { "com.kova.menu", null } });
            c.Lobby.CheckErased(wiped, 5, new System.Collections.Generic.Dictionary<string, int>()); say(wiped, "erased name");
            var tag = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(GorillaTagManager), "HandleTagBroadcast", new[] { typeof(NetPlayer), typeof(NetPlayer) }));
            log.LogInfo("LOOK bypass tag hook: " + (tag != null && tag.Postfixes.Count > 0));
            var watch = System.Diagnostics.Stopwatch.StartNew(); var busy = Fake("BUSY", rig);
            for (int i = 0; i < 2000; i++) send(busy, high + new Vector3(i % 40 * 0.4f, 0, 0));
            log.LogInfo("LOOK bypass cost per update: " + (watch.Elapsed.TotalMilliseconds / 2000).ToString("0.0000") + " ms");
        }

        static IEnumerator Tags(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            yield return Flat(c);
            var me = GorillaTagger.Instance.offlineVRRig; Plugin.MotionChecks.Value = false;
            rt = new RenderTexture(1000, 600, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 40; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = 1 << 30; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(0.12f, 0.2f, 0.14f);
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            var kinds = new[] { "Steam", "Meta Quest", "Meta PC", "Meta?", "Meta?", "Meta?", "Pico" }; var rates = new[] { 60, 120, 144, 72, 144, 0, 0 }; var hertz = new[] { 90, 120, 90, 72, 120, 0, 0 };
            for (int i = 0; i < kinds.Length; i++)
            {
                var t = Fake("PLAYER " + i, me); t.Data.Platform = kinds[i]; t.Target = rates[i]; t.Data.Hertz = hertz[i]; if (i == 1) t.Data.Detections.Add(Signatures.Odd("Speed Boost", "")); c.Lobby.Present.Clear(); c.Lobby.Present.Add(t);
                yield return new WaitForSeconds(0.7f); var tag = GameObject.Find("FozzyTag").transform; foreach (var x in tag.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = 30; bool sure; log.LogInfo("LOOK tag " + kinds[i] + " rate " + rates[i] + " -> " + Logos.For(kinds[i], rates[i], out sure) + " sure " + sure);
                yield return Shot(tag, "s" + i + "-tag", 0, 0, 1f, Vector3.down * 0.4f);
            }
            c.Lobby.Present.Clear(); Plugin.MotionChecks.Value = true; log.LogInfo("LOOK done");
        }

        static IEnumerator CamLook(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            yield return Flat(c); var hm = Camera.main.transform; Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up)); Vector3 h0 = hm.position;
            rt = new RenderTexture(1600, 1200, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 50; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask & ~(1 << 22) & ~(1 << 5);
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false; HideOthers(); Plugin.Theme.Value = "Blossom"; Plugin.CamFollow.Value = false; Plugin.CamTall.Value = false;
            if (!c.Cam.Shown) c.Cam.Show(); var m = GameObject.Find("FozzyCamera").transform; m.position = h0 + level * new Vector3(0, -0.02f, 0.9f); m.rotation = level; c.Cam.TestIgnoreView = true;
            c.Cam.TestPress("SELFIE"); yield return new WaitForSeconds(0.7f); yield return Shot(m, "s1-selfie", 0, 0, 0.44f, Vector3.zero); yield return Shot(m, "s2-side", 28, 12, 0.5f, Vector3.zero);
            c.Cam.TestPress("THIRD PERSON"); yield return new WaitForSeconds(1f); yield return Shot(m, "s3-third", 0, 0, 0.44f, Vector3.zero);
            c.Cam.TestPress("DRONE"); yield return new WaitForSeconds(0.6f); yield return Shot(m, "s4-drone", 0, 0, 0.44f, Vector3.zero);
            c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.4f); yield return Shot(m, "s5-more", 0, 0, 0.44f, Vector3.zero);
            c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.4f); yield return Shot(m, "s6-more2", 0, 0, 0.44f, Vector3.zero);
            c.Cam.TestPress("MORE"); c.Cam.TestPress("MORE"); c.Cam.TestPress("FIRST PERSON"); c.Cam.TestPress("RECORD"); yield return new WaitForSeconds(1.2f); yield return Shot(m, "s7-rec", 0, 0, 0.44f, Vector3.zero); c.Cam.TestPress("STOP");
            c.Cam.TestPress("SELFIE"); Plugin.CamFollow.Value = true; Vector3 was = m.position; m.position = h0 + level * new Vector3(0.3f, 0.1f, 4f); float far = Vector3.Distance(m.position, hm.position); yield return new WaitForSeconds(2.5f); log.LogInfo("LOOK follow: from " + far.ToString("0.00") + " to " + Vector3.Distance(m.position, hm.position).ToString("0.00") + " m, facing " + Vector3.Angle(m.forward, m.position - hm.position).ToString("0") + " degrees off"); Plugin.CamFollow.Value = false;
            log.LogInfo("LOOK " + c.Cam.Message + ", online: " + c.Counter.Line + ", " + c.Counter.Problem);
            Hand = new GameObject("TestHand").transform; Hand.position = h0 + level * new Vector3(-0.20f, -0.22f, 0.45f); Hand.rotation = level; var me = GorillaTagger.Instance.offlineVRRig; var other = new GameObject("TestHandR").transform; other.position = h0 + level * new Vector3(0.3f, -0.45f, 0.15f); me.leftHand.overrideTarget = Hand; me.rightHand.overrideTarget = other; m.position = h0 - Vector3.up * 3f; c.View.Show(true); c.Pages.TestGo("Settings"); yield return new WaitForSeconds(0.8f); eye.fieldOfView = 46; yield return Shot(c.View.Root.transform, "s8-menu", 0, 0, 0.44f, Vector3.right * 0.03f); c.View.Show(false);
            if (c.Signs.Board != null) yield return Shot(c.Signs.Board, "s9-board", 0, 0, 1.7f / c.Signs.Board.lossyScale.x, Vector3.up * 130 + Vector3.right * 60);
            log.LogInfo("LOOK done");
        }

        static IEnumerator Look(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            c.StartCoroutine(GiveUp());
            bool flat = Environment.GetEnvironmentVariable("FOZZY_LOOK") != "vr"; log.LogInfo("LOOK headset on " + UnityEngine.XR.XRSettings.isDeviceActive);
            if (!flat)
            {
                Plugin.Theme.Value = "Blossom"; if (!c.Cam.Shown) c.Cam.Show(); c.Cam.TestTab(); c.Cam.TestIgnoreView = false; yield return Snap("v1-game");
                c.Cam.Use(CameraMod.Shot.ThirdPerson); yield return Snap("v2-third"); c.Cam.Use(CameraMod.Shot.FirstPerson); yield return Snap("v3-first"); c.Cam.Selfie(); c.Cam.StartTest(); yield return Snap("v4-selfie-rec"); c.Cam.StopRecording(0); yield return new WaitForSeconds(1.5f); log.LogInfo("LOOK " + c.Cam.Message);
                foreach (bool on in new[] { true, false }) { if (!on) c.Cam.GameView(); yield return new WaitForSeconds(0.5f); int q = 0; float q0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - q0 < 2.5f) { q++; yield return null; } log.LogInfo("LOOK frames a second with camera on PC " + on + ": " + (q / 2.5f).ToString("0")); }
                log.LogInfo("LOOK done"); yield break;
            }
            if (Environment.GetEnvironmentVariable("FOZZY_LOOK") == "cam") { yield return CamLook(c, log); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_LOOK") == "tags") { yield return Tags(c, log); yield break; }
            yield return Flat(c);
            var me = GorillaTagger.Instance.offlineVRRig; var hm = Camera.main.transform; Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up)); Vector3 h0 = hm.position;
            rt = new RenderTexture(1600, 1200, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 46; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask & ~(1 << 22) & ~(1 << 5);
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            Hand = new GameObject("TestHand").transform; Hand.position = h0 + level * new Vector3(-0.20f, -0.22f, 0.45f); Hand.rotation = level;
            var other = new GameObject("TestHandR").transform; other.position = h0 + level * new Vector3(0.3f, -0.45f, 0.15f); other.rotation = level; me.leftHand.overrideTarget = Hand; me.rightHand.overrideTarget = other;
            foreach (var x in me.GetComponentsInChildren<TMPro.TMP_Text>(true)) { var r = x.GetComponent<Renderer>(); if (r != null) r.forceRenderingOff = true; }
            HideOthers(); string theme = Plugin.Theme.Value; Plugin.MotionChecks.Value = false; Plugin.Theme.Value = "Blossom";
            var box = me.GetComponentInParent<RigContainer>(); log.LogInfo("LOOK own stats target " + GTPlayerStats.TargetFPS + " fps " + GTPlayerStats.FPS + " flags " + (int)GTPlayerStats.SystemPropertiesFlags);
            var bob = Fake("BANANABOB", me, "iisStupidMenu", "GrateVersion"); bob.Data.UserId = "A1B2C3D4E5F60789"; bob.Data.Platform = "Meta Quest"; bob.Target = 120; bob.Data.Fps = 118; bob.Data.Ping = 42; bob.Data.TopSpeed = 6.8f;
            bob.Data.HeadsetFlags = 8192; bob.Data.Detections.Add(Headset.Check(8192)); c.Lobby.Present.Add(bob);
            Tracked moves = null; try { moves = MoveTest(c, log); } catch (Exception e) { log.LogError("LOOK moves failed " + e); } var p2 = Fake("MOSSY", me); if (moves != null) p2.Data.Detections.AddRange(moves.Data.Detections); p2.Data.Fps = 72; p2.Data.Platform = "Meta Quest"; c.Lobby.Present.Add(p2);
            c.View.Show(true); c.Pages.OpenPlayer(bob); yield return new WaitForSeconds(0.9f); eye.fieldOfView = 62; var hd = new GameObject("TestHead2").transform; hd.SetPositionAndRotation(h0, level); c.Pages.OpenPlayer(p2); yield return new WaitForSeconds(0.6f); yield return Shot(hd, "l1-moves", 2, 12, 0f, Vector3.zero); c.Pages.OpenPlayer(bob); yield return new WaitForSeconds(0.6f); Plugin.MenuHold.Value = Plugin.HoldInPalm; yield return new WaitForSeconds(0.2f); yield return Shot(hd, "l1-hold", 2, 12, 0f, Vector3.zero); Hand.rotation = level * Quaternion.Euler(0, 0, 90f); yield return new WaitForSeconds(0.2f); yield return Shot(hd, "l1-hold2", 2, 12, 0f, Vector3.zero); Hand.rotation = level; Plugin.MenuHold.Value = Plugin.HoldFloat; yield return new WaitForSeconds(0.2f); var p3 = Fake("LONGNAMEMAN", me, "Gorilla Historical Teleporter", "Computer Interface Commands"); p3.Data.Platform = "Steam"; c.Lobby.Present.Add(p3); yield return Shot(hd, "l1-panel", 2, 12, 0f, Vector3.zero); foreach (var pg in new[] { "Players", "Detections", "Mod list", "Settings" }) { c.Pages.TestGo(pg); yield return new WaitForSeconds(0.6f); eye.fieldOfView = 46; yield return Shot(c.View.Root.transform, "l1-" + pg, 0, 0, 0.44f, Vector3.right * 0.03f); } c.Pages.OpenPlayer(p3); yield return new WaitForSeconds(0.9f); eye.fieldOfView = 62; yield return Shot(hd, "l1-long", 2, 12, 0f, Vector3.zero); int had = p3.Data.Detections.Count; c.View.Refresh.Press(); log.LogInfo("LOOK refresh pressed, flags on that player before " + had + " after " + p3.Data.Detections.Count + ", players kept " + c.Lobby.Present.Count); c.View.Show(false);
            eye.fieldOfView = 46; if (c.Signs.Board != null) { yield return Shot(c.Signs.Board, "l2-board", 0, 0, 1.7f / c.Signs.Board.lossyScale.x, Vector3.up * 130 + Vector3.right * 60);
                var iv = c.Signs.Invite; log.LogInfo("LOOK board scale " + c.Signs.Board.lossyScale.x + " button " + iv.position + " shown " + iv.gameObject.activeInHierarchy + " invite " + Plugin.Invite);
                foreach (var hit in Physics.OverlapBox(iv.position, new Vector3(0.12f, 0.06f, 0.005f), iv.rotation)) log.LogInfo("LOOK touching " + hit.name);
                c.Signs.TestTip = iv.position - iv.forward * 0.2f; yield return null; yield return null; c.Signs.TestTip = iv.position; yield return null; yield return null; log.LogInfo("LOOK board button pressed " + Plugin.JustOpened); c.Signs.TestTip = null; yield return Shot(iv, "l2-button", 0, 0, 0.8f, Vector3.zero); }
            if (!c.Cam.Shown) c.Cam.Show(); var m = GameObject.Find("FozzyCamera").transform; log.LogInfo("LOOK live at start " + c.Cam.Live);
            m.position = h0 + level * new Vector3(0, -0.02f, 0.9f); m.rotation = level; c.Cam.TestIgnoreView = true; yield return new WaitForSeconds(0.4f); eye.fieldOfView = 50; yield return Shot(m, "l3-tablet", 0, 0, 0.44f, Vector3.zero); Plugin.CamTall.Value = false; c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.5f); yield return Shot(m, "l3-tablet2", 0, 0, 0.44f, Vector3.zero);
            c.Cam.TestPress("SELFIE"); log.LogInfo("LOOK selfie " + c.Cam.IsSelfie + ", on PC " + c.Cam.Live); yield return Snap("l4-selfie");
            c.Cam.TestTab(); c.Cam.Use(CameraMod.Shot.FirstPerson); yield return Snap("l5-first"); c.Cam.Use(CameraMod.Shot.ThirdPerson); c.Cam.TestWindow.TestMore(true); yield return Snap("l6-third"); c.Cam.TestWindow.TestMore(false);
            c.Cam.Use(CameraMod.Shot.Follow); yield return Snap("l7-follow"); c.Cam.Use(CameraMod.Shot.Spectate); c.Cam.StartTest(); yield return Snap("l8-spectate-rec"); c.Cam.StopRecording(0);
            yield return new WaitForSeconds(1.5f); log.LogInfo("LOOK " + c.Cam.Message); c.Cam.TestTab();
            foreach (bool on in new[] { true, false }) { if (!on) c.Cam.GameView(); c.Cam.TestIgnoreView = false; yield return new WaitForSeconds(0.5f); int n = 0; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 2.5f) { n++; yield return null; } log.LogInfo("LOOK frames a second with camera on PC " + on + ": " + (n / 2.5f).ToString("0")); }
            yield return Snap("l9-gameview"); log.LogInfo("LOOK live after game view " + c.Cam.Live);
            Plugin.Theme.Value = theme; Plugin.MotionChecks.Value = true; me.leftHand.overrideTarget = null; me.rightHand.overrideTarget = null; log.LogInfo("LOOK done");
        }

        static IEnumerator FlyTest(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            yield return Flat(c); bool tall = Plugin.CamTall.Value; Plugin.CamTall.Value = false; Plugin.CamSmooth.Value = 0; Plugin.CamFps.Value = 30;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 72;
            c.Cam.TestTab(); c.Cam.Use(CameraMod.Shot.ThirdPerson); yield return new WaitForSeconds(6f); var kb = InputSystem.AddDevice<Keyboard>(); kb.MakeCurrent();
            foreach (bool rec in new[] { false, false, true }) foreach (bool raw in new[] { true, false })
            {
                CameraMod.TestRaw = raw; c.Cam.Use(CameraMod.Shot.ThirdPerson); yield return new WaitForSeconds(1f); c.Cam.Use(CameraMod.Shot.Free); if (rec) c.Cam.StartTest(); yield return new WaitForSeconds(1f);
                var path = c.Cam.TestPath = new System.Collections.Generic.List<Vector4>(); float t0 = Time.realtimeSinceStartup;
                float down0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - down0 < 3.5f) { if (!kb.wKey.isPressed) InputSystem.QueueStateEvent(kb, new KeyboardState(UnityEngine.InputSystem.Key.W)); if (Keyboard.current != kb) kb.MakeCurrent(); yield return null; } int mid = path.Count; InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return new WaitForSeconds(2f); float took = Time.realtimeSinceStartup - t0; c.Cam.TestPath = null; if (rec) c.Cam.StopRecording(0);
                { string s = ""; int q = 0; for (int i = 1; i < path.Count; i++) if (path[i].w - path[q].w >= 0.4f) { s += (((Vector3)path[i] - (Vector3)path[q]).magnitude / (path[i].w - path[q].w)).ToString("0.00") + " "; q = i; } log.LogInfo("FLY speeds " + s + "| test keyboard current " + (Keyboard.current == kb) + ", real keys " + Keyboard.current.anyKey.isPressed); } float jolt = 0, was = 0, sum = 0, dev = 0; var steady = new System.Collections.Generic.List<float>();
                for (int i = 1; i < path.Count; i++) { float step = ((Vector3)path[i] - (Vector3)path[i - 1]).magnitude, speed = step / Mathf.Max(0.001f, path[i].w - path[i - 1].w); jolt = Mathf.Max(jolt, Mathf.Abs(speed - was)); was = speed; if (i > mid * 0.75f && i < mid) steady.Add(rec ? step : speed); }
                foreach (var x in steady) sum += x; float mean = sum / Mathf.Max(1, steady.Count); foreach (var x in steady) dev += (x - mean) * (x - mean);
                log.LogInfo("FLY " + (rec ? "recording " : "PC view ") + (raw ? "old" : "new") + ": " + (path.Count / took).ToString("0") + " pictures a second, uneven steps " + (100 * Mathf.Sqrt(dev / Mathf.Max(1, steady.Count)) / Mathf.Max(0.0001f, mean)).ToString("0.00") + "%, biggest jolt " + jolt.ToString("0.00") + " m/s, went " + ((Vector3)path[0] - (Vector3)path[path.Count - 1]).magnitude.ToString("0.0") + " m, still at the end " + (was < 0.05f)); yield return new WaitForSeconds(1.5f);
            }
            CameraMod.TestRaw = false; Plugin.CamTall.Value = tall; log.LogInfo("FLY done");
        }

        static IEnumerator BigEyes(BepInEx.Logging.ManualLogSource log)
        { var eyes = new Camera[2]; var rts = new RenderTexture[2]; for (int e = 0; e < 2; e++) { var go = new GameObject("FozzyBigEye"); eyes[e] = go.AddComponent<Camera>(); eyes[e].CopyFrom(eye); go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false; eyes[e].enabled = true; eyes[e].fieldOfView = 95; rts[e] = new RenderTexture(1832, 1920, 32) { antiAliasing = 4 }; eyes[e].targetTexture = rts[e]; go.transform.SetPositionAndRotation(eye.transform.position + eye.transform.right * 0.06f * e, eye.transform.rotation); } string keepShade = Plugin.Shader.Value; var pipe = UniversalRenderPipeline.asset; int smoothEdges = pipe.msaaSampleCount; log.LogInfo("SHADE game edge samples " + smoothEdges); pipe.msaaSampleCount = 4; foreach (int i in new[] { 0, 1, 2, 1, 0 }) { Plugin.Shader.Value = Shaders.NameOf(i); yield return new WaitForSeconds(0.4f); int n = 0; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 2f) { n++; yield return null; } log.LogInfo("SHADE two headset views " + Shaders.NameOf(i) + " " + (n / 2f).ToString("0") + " fps"); { var was = RenderTexture.active; var flat = RenderTexture.GetTemporary(1832, 1920, 0); Graphics.Blit(rts[0], flat); RenderTexture.active = flat; var t = new Texture2D(1832, 1920); t.ReadPixels(new Rect(0, 0, 1832, 1920), 0, 0); t.Apply(); RenderTexture.active = was; RenderTexture.ReleaseTemporary(flat); File.WriteAllBytes(Path.Combine(dir, "s5-eye" + i + ".png"), t.EncodeToPNG()); } } Plugin.Shader.Value = keepShade; pipe.msaaSampleCount = smoothEdges; foreach (var e in eyes) UnityEngine.Object.Destroy(e.gameObject); }

        static IEnumerator Shade(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            bool vr = UnityEngine.XR.XRSettings.isDeviceActive; log.LogInfo("SHADE headset on " + vr); if (!vr) yield return Flat(c);
            string before = Plugin.Shader.Value; bool tall = Plugin.CamTall.Value; Plugin.CamTall.Value = false;
            var hm = Camera.main.transform; Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up)); Vector3 h0 = hm.position;
            rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 75; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask & ~(1 << 22) & ~(1 << 5);
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            var hd = new GameObject("TestHead2").transform; hd.SetPositionAndRotation(h0, level);
            Hand = new GameObject("TestHand").transform; Hand.position = h0 + level * new Vector3(-0.20f, -0.22f, 0.45f); Hand.rotation = level; Plugin.MenuHold.Value = Plugin.HoldFloat;
            yield return new WaitForSeconds(8f);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            c.View.Show(true); c.Pages.TestGo("Customize"); yield return new WaitForSeconds(0.7f); yield return Shot(c.View.Root.transform, "s0-customize", 0, 0, 0.44f, Vector3.right * 0.03f);
            c.Pages.TestGo("Shaders"); yield return new WaitForSeconds(0.7f); yield return Shot(c.View.Root.transform, "s0-shaders", 0, 0, 0.44f, Vector3.right * 0.03f); c.View.Show(false);
            for (int i = 0; i < Shaders.Count; i++)
            {
                Plugin.Shader.Value = Shaders.NameOf(i); yield return new WaitForSeconds(0.3f); yield return Shot(hd, "s1-a" + i, 0, 14, 0f, Vector3.zero); yield return Shot(hd, "s1-b" + i, 200, 14, 0f, Vector3.zero);
                int n = 0; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 1.5f) { n++; yield return null; } log.LogInfo("SHADE " + Shaders.NameOf(i) + " " + (n / 1.5f).ToString("0") + " fps");
            }
            if (!vr) { yield return BigEyes(log); log.LogInfo("SHADE light ready " + Gpu.Ready + " problem " + Gpu.Problem + " draws " + Gpu.Draws + " | " + Gpu.Seen); foreach (int i in new[] { 0, 1, 2 }) { Plugin.Shader.Value = Shaders.NameOf(i); yield return Snap("s3-game" + i); } c.Cam.TestTab(); c.Cam.Use(CameraMod.Shot.ThirdPerson); foreach (int i in new[] { 1, 2 }) { Plugin.Shader.Value = Shaders.NameOf(i); yield return Snap("s4-view" + i); } c.Cam.StartTest(); foreach (int i in new[] { 0, 1, 2 }) { Plugin.Shader.Value = Shaders.NameOf(i); yield return Snap("s2-pc" + i); } c.Cam.StopRecording(0); yield return new WaitForSeconds(1.5f); log.LogInfo("SHADE " + c.Cam.Message); }
            else
            {
                var pipe = UniversalRenderPipeline.asset; int edges = pipe.msaaSampleCount;
                foreach (int i in new[] { 0, 1, 2, 3 })
                {
                    Plugin.Shader.Value = Shaders.NameOf(i == 3 ? 1 : i); if (i == 3) pipe.msaaSampleCount = 4;
                    yield return new WaitForSeconds(1f); int d0 = Gpu.HeadsetDraws, f0 = Time.frameCount; yield return new WaitForSeconds(1.5f);
                    log.LogInfo("SHADE headset " + Shaders.NameOf(i == 3 ? 1 : i) + " edges " + pipe.msaaSampleCount + ": " + (Gpu.HeadsetDraws - d0) + " eye pictures in " + (Time.frameCount - f0) + " frames");
                    yield return new WaitForEndOfFrame();
                    var shows = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>(); SubsystemManager.GetSubsystems(shows);
                    var both = shows.Count == 0 ? null : shows[0].GetRenderTextureForRenderPass(0);
                    if (both == null) { log.LogInfo("SHADE no eye picture"); continue; }
                    for (int e = 0; e < Mathf.Min(2, both.volumeDepth); e++)
                    {
                        var flat = RenderTexture.GetTemporary(both.width, both.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(both, flat, e, 0);
                        var was = RenderTexture.active; RenderTexture.active = flat; var t = new Texture2D(both.width, both.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, both.width, both.height), 0, 0); t.Apply(); RenderTexture.active = was; RenderTexture.ReleaseTemporary(flat);
                        File.WriteAllBytes(Path.Combine(dir, "s6-eye" + i + (e == 0 ? "left" : "right") + ".png"), t.EncodeToPNG());
                    }
                }
                pipe.msaaSampleCount = edges;
            }
            if (vr) foreach (int i in new[] { 0, 1, 2 }) { Plugin.Shader.Value = Shaders.NameOf(i); yield return new WaitForSeconds(0.3f); yield return new WaitForEndOfFrame(); var shot = ScreenCapture.CaptureScreenshotAsTexture(ScreenCapture.StereoScreenCaptureMode.BothEyes); File.WriteAllBytes(Path.Combine(dir, "s3-vr" + i + ".png"), shot.EncodeToPNG()); }
            Plugin.Shader.Value = before; Plugin.CamTall.Value = tall; log.LogInfo("SHADE main camera passes " + Shaders.MainSeen + " of " + Shaders.AllSeen);  log.LogInfo("SHADE stereo " + UnityEngine.XR.XRSettings.stereoRenderingMode + " eye " + UnityEngine.XR.XRSettings.eyeTextureWidth + "x" + UnityEngine.XR.XRSettings.eyeTextureHeight + " headset draws " + Gpu.HeadsetDraws + " missed " + Gpu.HeadsetFailed + " | " + Gpu.Seen); log.LogInfo("SHADE problem " + Gpu.Problem); log.LogInfo("SHADE done");
        }

        static IEnumerator Rec(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            log.LogInfo("REC headset on " + UnityEngine.XR.XRSettings.isDeviceActive); if (!UnityEngine.XR.XRSettings.isDeviceActive) yield return Flat(c);
            Plugin.CamTall.Value = false; Plugin.CamSmooth.Value = 0; int fps = Plugin.CamFps.Value; if (!c.Cam.Shown) c.Cam.Show(); c.Cam.Use(CameraMod.Shot.Orbit); c.Cam.OrbitSpeed = 60f;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 72; yield return new WaitForSeconds(1.5f); float idle = 0, i0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - i0 < 6f) { yield return null; idle = Mathf.Max(idle, Time.unscaledDeltaTime); } log.LogInfo("REC worst frame before recording " + (idle * 1000).ToString("0") + " ms");
            foreach (var way in new[] { new Vector2Int(30, 720), new Vector2Int(60, 720), new Vector2Int(60, 1080) })
            {
                Plugin.CamFps.Value = way.x; Plugin.CamHeight.Value = way.y; yield return new WaitForSeconds(0.3f); c.Cam.StartTest(); yield return new WaitForSeconds(0.5f);
                int n = 0; float worst = 0, when = 0, t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 8f) { n++; yield return null; if (Time.unscaledDeltaTime > worst) { worst = Time.unscaledDeltaTime; when = Time.realtimeSinceStartup - t0; } }
                log.LogInfo("REC mic " + c.Cam.TestMic.State()); c.Cam.StopRecording(0); log.LogInfo("REC " + way + " game fps while recording " + (n / 8f).ToString("0.0") + ", worst frame " + (worst * 1000).ToString("0") + " ms at " + when.ToString("0.0") + " s, loudness " + c.Cam.TestMic.Loudest.ToString("0.0000") + " in " + c.Cam.TestMic.Blocks + " blocks"); yield return new WaitForSeconds(2f); log.LogInfo("REC " + c.Cam.Message);
            }
            Plugin.CamFps.Value = fps; c.Cam.Hide();
            var rig = GorillaTagger.Instance.offlineVRRig; Plugin.MenuHold.Value = Plugin.HoldInPalm; c.View.Show(true); Hand = new GameObject("TestHand").transform; rig.leftHand.overrideTarget = Hand; var gp = GorillaLocomotion.GTPlayer.Instance; Vector3 at0 = gp.transform.position; var bone = rig.leftHandTransform;
            Vector3 lo = Vector3.one * 99, hi = -lo; float turn = 0, off = 0; Quaternion q0 = Quaternion.identity; var end = new WaitForEndOfFrame();
            for (int i = 0; i < 300; i++)
            {
                float a = i * 0.09f; gp.transform.position = at0 + new Vector3(Mathf.Sin(a) * 0.4f, 0, 0); var h = Camera.main.transform;
                Hand.position = h.position + h.forward * 0.4f + new Vector3(-0.15f + 0.05f * Mathf.Sin(a * 2.3f), -0.15f + 0.08f * Mathf.Cos(a * 1.7f), 0); Hand.rotation = Quaternion.Euler(20 * Mathf.Sin(a), 25 * Mathf.Cos(a * 1.3f), 15 * Mathf.Sin(a * 0.7f));
                yield return end; if (i < 20) continue;
                Vector3 p = bone.InverseTransformPoint(c.View.Root.transform.position); Quaternion q = Quaternion.Inverse(bone.rotation) * c.View.Root.transform.rotation; if (i == 20) q0 = q;
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); turn = Mathf.Max(turn, Quaternion.Angle(q0, q)); off = Mathf.Max(off, Quaternion.Angle(c.View.Root.transform.rotation * Quaternion.Inverse(Quaternion.Euler(Plugin.PalmTilt.Value, 0, 0)), Hand.rotation));
            }
            log.LogInfo("REC hold wiggle " + ((hi - lo).magnitude * 1000).ToString("0.00") + " mm, " + turn.ToString("0.00") + " degrees, off the controller by " + off.ToString("0.0") + " degrees, tilt " + Plugin.PalmTilt.Value); rig.leftHand.overrideTarget = null; Hand = null;
            log.LogInfo("REC done");
        }
        static IEnumerator Flat(Checker c)
        {
            if (UnityEngine.XR.XRSettings.isDeviceActive)
            {
                var kind = Type.GetType("UnityEngine.XR.Management.XRGeneralSettings, Unity.XR.Management"); var all = kind.GetProperty("Instance").GetValue(null); var man = all.GetType().GetProperty("Manager").GetValue(all);
                man.GetType().GetMethod("StopSubsystems").Invoke(man, null); man.GetType().GetMethod("DeinitializeLoader").Invoke(man, null);
                yield return new WaitForSeconds(0.5f);
                foreach (var d in Camera.main.GetComponents<MonoBehaviour>()) if (d.GetType().Name.Contains("Tracked")) d.enabled = false;
                Camera.main.transform.localPosition = Vector3.zero; Camera.main.transform.localRotation = Quaternion.identity; yield return new WaitForSeconds(1f);
            }
            Plugin.UpdateBoard.Value = true; float waited = Time.realtimeSinceStartup; while (c.Signs.Board == null && Time.realtimeSinceStartup - waited < 20f) yield return null;
            Plugin.Log.LogInfo("LOOK board after " + (Time.realtimeSinceStartup - waited).ToString("0.0") + "s, ready " + (c.Signs.Board != null));
            var gp = GorillaLocomotion.GTPlayer.Instance; var eyeAt = Camera.main.transform; int mask = gp.locomotionEnabledLayers;
            var board = c.Signs.Board; Vector3 look = Vector3.ProjectOnPlane(-board.forward, Vector3.up).normalized, spot = board.position + look * 1.9f; RaycastHit floor; float far = 0;
            if (Physics.Raycast(spot, Vector3.down, out floor, 6f, mask, QueryTriggerInteraction.Ignore)) { spot = floor.point + Vector3.up * 0.75f; far = floor.distance; }
            foreach (var body in gp.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
            gp.TeleportTo(gp.transform.position + spot - eyeAt.position, Quaternion.LookRotation(look));
            yield return new WaitForSeconds(0.7f);
            Plugin.Log.LogInfo("SITE spot " + spot + " head " + eyeAt.position + " clear " + far);
        }

        static IEnumerator Site(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            c.StartCoroutine(GiveUp()); yield return Flat(c); Plugin.CamTall.Value = false; Plugin.CamSmooth.Value = 4;
            var me = GorillaTagger.Instance.offlineVRRig; var hm = Camera.main.transform; Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up));
            rt = new RenderTexture(1600, 1200, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 62; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask & ~(1 << 22) & ~(1 << 5);
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            Vector3 h0 = hm.position;
            Hand = new GameObject("TestHand").transform; Hand.position = h0 + level * new Vector3(-0.20f, -0.22f, 0.45f); Hand.rotation = level;
            var other = new GameObject("TestHandR").transform; other.position = h0 + level * new Vector3(0.3f, -0.45f, 0.15f); other.rotation = level;
            me.leftHand.overrideTarget = Hand; me.rightHand.overrideTarget = other;
            foreach (var x in me.GetComponentsInChildren<TMPro.TMP_Text>(true)) { var r = x.GetComponent<Renderer>(); if (r != null) r.forceRenderingOff = true; }
            var hd = new GameObject("TestHead2").transform; hd.SetPositionAndRotation(h0, level); me.head.overrideTarget = hd;
            var cc = GorillaNetworking.CosmeticsController.instance;
            foreach (var want in new[] { "Hat", "Badge", "Fur" })
            {
                int tried = 0;
                foreach (var item in cc.allCosmetics.ToArray())
                {
                    if (item.itemCategory.ToString() != want || item.isNullItem || ++tried < 6) continue;
                    me.cosmeticsObjectRegistry.Cosmetic(item.itemName); GorillaNetworking.CosmeticItemInstance got = null; float limit = Time.time + 3f;
                    while (Time.time < limit && !me.cosmeticsObjectRegistry.TryGetLoaded(item.itemName, out got)) yield return null;
                    if (got == null || got.objects.Count == 0) { if (tried > 9) break; continue; }
                    got.EnableItem((GorillaNetworking.CosmeticsController.CosmeticSlots)Enum.Parse(typeof(GorillaNetworking.CosmeticsController.CosmeticSlots), want), me); break;
                }
            }
            string theme = Plugin.Theme.Value; Plugin.MotionChecks.Value = false;
            var bob = Fake("BANANABOB", me, "iisStupidMenu", "GrateVersion"); bob.Data.UserId = "A1B2C3D4E5F60789"; bob.Data.TopSpeed = 6.8f; bob.Data.TopReach = 0.81f; bob.Data.Platform = "Meta Quest"; bob.Target = 120; bob.Data.Fps = 118; bob.Data.Ping = 42; bob.Data.HeadsetFlags = 8192; bob.Data.Detections.Add(Headset.Check(8192));
            c.Lobby.Present.Add(bob);
            Tracked moves = null; try { moves = MoveTest(c, log); } catch (Exception e) { log.LogError("LOOK moves failed " + e); } var p2 = Fake("MOSSY", me); if (moves != null) p2.Data.Detections.AddRange(moves.Data.Detections); p2.Data.Fps = 72; p2.Data.Platform = "Meta"; c.Lobby.Present.Add(p2);
            var p3 = Fake("PEBBLE", me, "GrateVersion"); p3.Data.Fps = 120; c.Lobby.Present.Add(p3);
            var p4 = Fake("TREETOP", me); p4.Data.Fps = 90; c.Lobby.Present.Add(p4);
            HideOthers();
            c.View.Show(true); Plugin.Theme.Value = "Blossom"; c.Pages.OpenPlayer(bob); yield return new WaitForSeconds(0.9f); HideOthers();
            yield return Shot(hd, "s1-hero", 2, 12, 0f, Vector3.zero);
            eye.fieldOfView = 30; yield return Shot(c.View.Root.transform.Find("MiniPlayer"), "s2-mini", 0, 5, 0.42f, Vector3.zero);
            eye.fieldOfView = 46; var root = c.View.Root.transform;
            eye.nearClipPlane = 0.4f; c.Pages.TestGo("Players"); yield return new WaitForSeconds(0.7f); yield return Shot(root, "s3-players", 0, 0, 0.62f, Vector3.zero);
            c.Pages.TestGo("Settings"); yield return new WaitForSeconds(0.6f);
            foreach (var n in new[] { "Blossom", "Purple", "Teal", "Gold", "Red", "Black" }) { Plugin.Theme.Value = n; yield return new WaitForSeconds(0.25f); yield return Shot(root, "s4-" + n, 0, 0, 0.62f, Vector3.zero); }
            Plugin.Theme.Value = "Blossom"; c.View.Show(false); eye.fieldOfView = 60; eye.nearClipPlane = 0.02f;
            if (c.Signs.Board != null) yield return Shot(c.Signs.Board, "s5-board", 0, 0, 1.7f / c.Signs.Board.lossyScale.x, Vector3.up * 130);
            if (!c.Cam.Shown) c.Cam.Show(); c.Cam.TestIgnoreView = true; var m = GameObject.Find("FozzyCamera").transform;
            m.position = h0 + level * new Vector3(0, -0.02f, 0.9f); m.rotation = level; yield return new WaitForSeconds(0.6f); eye.fieldOfView = 50; yield return Shot(m, "s6-camera", 14, 6, 0.44f, Vector3.zero);
            m.position = h0 + level * new Vector3(0, -3f, 0);
            c.Cam.Use(CameraMod.Shot.Orbit); yield return new WaitForSeconds(2.5f); c.Cam.Photo(); yield return new WaitForSeconds(1.5f); log.LogInfo("SITE photo " + c.Cam.Message);
            yield return new WaitForSeconds(3f); c.Cam.Photo(); yield return new WaitForSeconds(1.5f); log.LogInfo("SITE photo " + c.Cam.Message);
            c.Cam.TestTab(); yield return new WaitForSeconds(0.5f); ScreenCapture.CaptureScreenshot(Path.Combine(dir, "s7-window.png"), 1); yield return new WaitForSeconds(0.6f); c.Cam.TestTab();
            Plugin.Theme.Value = theme; Plugin.MotionChecks.Value = true; me.leftHand.overrideTarget = null; me.rightHand.overrideTarget = null; log.LogInfo("SITE done");
        }

        static IEnumerator GiveUp() { yield return new WaitForSecondsRealtime(50f); Application.Quit(); }

        static IEnumerator Fresh(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            var me = GorillaTagger.Instance.offlineVRRig; var hm = Camera.main.transform; Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up));
            rt = new RenderTexture(1000, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 70; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask;
            go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            Hand = new GameObject("TestHand").transform; Hand.position = hm.position + level * new Vector3(-0.20f, -0.22f, 0.45f); Hand.rotation = level;
            var other = new GameObject("TestHandR").transform; other.position = hm.position + level * new Vector3(0.25f, -0.4f, 0.2f); other.rotation = level;
            me.leftHand.overrideTarget = Hand; me.rightHand.overrideTarget = other;
            var hd = new GameObject("TestHead2").transform; hd.SetPositionAndRotation(hm.position, level);
            c.StartCoroutine(GiveUp()); string hold = Plugin.MenuHold.Value; log.LogInfo("NEW hold after start " + hold);
            var a = Fake("BOB", me, "iisStupidMenu", "GrateVersion"); a.Data.Created = null; a.AskedDate = false; a.Data.TopSpeed = 0; a.Data.TopReach = 0;
            for (int n = 0; n < 60 && !PlayFab.PlayFabClientAPI.IsClientLoggedIn(); n++) yield return new WaitForSeconds(0.25f);
            a.Data.UserId = GorillaNetworking.PlayFabAuthenticator.instance.GetPlayFabPlayerId();
            c.View.Show(true); eye.nearClipPlane = 0.4f; c.Pages.TestGo("Players"); yield return new WaitForSeconds(0.7f);
            var side = c.View.Root.transform.Find("Details").gameObject; log.LogInfo("NEW side panel on the list page " + side.activeSelf);
            if (string.IsNullOrEmpty(a.Data.UserId)) log.LogInfo("NEW date skipped, not logged in"); else c.Lobby.AskDate(a);
            c.Lobby.Present.Add(a); c.Pages.OpenPlayer(a); yield return new WaitForSeconds(1.6f);
            log.LogInfo("NEW side panel on a player " + side.activeSelf + ", pieces " + c.Mini.Pieces + ", wearing " + (me.cosmeticSet == null ? 0 : System.Linq.Enumerable.Count(me.cosmeticSet.items, i => !i.isNullItem)));
            var game = GorillaNetworking.PlayFabAuthenticator.instance.GetPlayFabAccountCreationDate();
            log.LogInfo("NEW date found " + (a.Data.Created != null) + ", same day as the game's own date " + (a.Data.Created != null && Math.Abs((a.Data.Created.Value - game).TotalDays) < 1.1) + ", note " + a.DateNote);
            a.Data.Created = new DateTime(2023, 3, 14); yield return new WaitForSeconds(0.6f);
            var root = c.View.Root.transform;
            yield return Shot(hd, "n1-palm", 8, 14, 0f, Vector3.zero);
            var cc = GorillaNetworking.CosmeticsController.instance; var on = new System.Collections.Generic.List<string>();
            foreach (var want in new[] { "Hat", "Face", "Badge", "Fur" })
            {
                int tried = 0;
                foreach (var item in cc.allCosmetics.ToArray())
                {
                    if (item.itemCategory.ToString() != want || item.isNullItem || ++tried < 6) continue;
                    me.cosmeticsObjectRegistry.Cosmetic(item.itemName); GorillaNetworking.CosmeticItemInstance got = null; float limit = Time.time + 3f;
                    while (Time.time < limit && !me.cosmeticsObjectRegistry.TryGetLoaded(item.itemName, out got)) yield return null;
                    if (got == null || got.objects.Count == 0) { if (tried > 9) break; continue; }
                    got.EnableItem((GorillaNetworking.CosmeticsController.CosmeticSlots)Enum.Parse(typeof(GorillaNetworking.CosmeticsController.CosmeticSlots), want), me); on.Add(want + "=" + item.displayName); break;
                }
            }
            yield return new WaitForSeconds(1.2f);
            log.LogInfo("NEW put on " + string.Join(", ", on) + " ; pieces " + c.Mini.Pieces);
            foreach (var r in me.GetComponentsInChildren<Renderer>(false)) if (r is MeshRenderer || r is SkinnedMeshRenderer) log.LogInfo("NEW   part " + r.name + " layer " + r.gameObject.layer + " on " + r.enabled + " off " + r.forceRenderingOff + " mat " + (r.sharedMaterial == null ? "none" : r.sharedMaterial.shader.name) + " away " + (r.transform.position - me.transform.position).magnitude.ToString("0.00"));
            eye.fieldOfView = 30; var mini = root.Find("MiniPlayer"); a.Data.Name = "BOB"; c.View.Show(false); yield return null; yield return null; c.View.Show(true); c.Pages.OpenPlayer(a); yield return new WaitForSeconds(0.3f);
            yield return Shot(mini, "n2-mini", 0, 5, 0.42f, Vector3.zero);            Plugin.MenuHold.Value = Plugin.HoldFloat; eye.fieldOfView = 70; yield return new WaitForSeconds(0.3f); yield return Shot(hd, "n3-float", 8, 14, 0f, Vector3.zero); Plugin.MenuHold.Value = hold;
            c.View.Click.Play("buttonpress", false); yield return null; log.LogInfo("NEW button sound playing " + me.rightHandPlayer.isPlaying); yield return new WaitForSeconds(0.4f);
            c.View.Click.Play("SFX_FishingReelClick01", true); yield return null; log.LogInfo("NEW camera sound playing " + me.leftHandPlayer.isPlaying);
            c.View.Show(false);
            Func<bool> arms = () => a.Data.Detections.Exists(x => x.Name.StartsWith("Long arms"));
            Vector3 h0 = hm.position; Hand.position = h0 + level * new Vector3(-1.5f, 0.2f, 0.4f);
            float t0 = Time.time; while (Time.time - t0 < 6f) { float s = 0.5f + 0.5f * Mathf.Sin((Time.time - t0) * 5.2f); other.position = h0 + level * new Vector3(0.2f, -0.3f - 0.45f * s, 0.2f); yield return null; }
            log.LogInfo("NEW lost left hand, right hand swinging: flagged " + arms() + ", panel says " + a.Arms.Tracking);
            t0 = Time.time; while (Time.time - t0 < 20f && !arms()) { float w = (Time.time - t0) * 4.8f; Hand.position = h0 + level * new Vector3(-0.2f, -0.45f - 0.45f * (1 + Mathf.Sin(w)), 0.1f); other.position = h0 + level * new Vector3(0.2f, -0.45f - 0.45f * (1 + Mathf.Sin(w + 3.1f)), 0.1f); yield return null; }
            log.LogInfo("NEW both hands swinging to 1.35 m: flagged " + arms() + " after " + (Time.time - t0).ToString("0.0") + " s, reaches " + a.Arms.Reaches);
            Hand.position = h0 + level * new Vector3(-0.20f, -0.22f, 0.45f); other.position = h0 + level * new Vector3(0.25f, -0.4f, 0.2f);
            if (!c.Cam.Shown) c.Cam.Show(); c.Cam.TestIgnoreView = true; var cam = GameObject.Find("FozzyCameraView").GetComponent<Camera>(); var m = GameObject.Find("FozzyCamera").transform;
            m.position = h0 + level * new Vector3(0, 0, 0.9f); m.rotation = level; yield return new WaitForSeconds(0.3f);
            c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.3f); c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.4f); eye.fieldOfView = 50; yield return Shot(m, "n4-misc2", 0, 0, 0.42f, Vector3.zero);
            c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.4f); yield return Shot(m, "n5-misc3", 0, 0, 0.42f, Vector3.zero); c.Cam.TestPress("MORE");
            Plugin.CamLevel.Value = false; m.rotation = level * Quaternion.Euler(0, 0, 30); yield return new WaitForSeconds(2.2f); float r1 = Mathf.DeltaAngle(0, cam.transform.eulerAngles.z); Plugin.CamLevel.Value = true; yield return new WaitForSeconds(2.2f); float r2 = Mathf.DeltaAngle(0, cam.transform.eulerAngles.z); Plugin.CamLevel.Value = false; m.rotation = level;
            log.LogInfo("NEW camera tilted 30: picture tilt " + r1.ToString("0") + ", with level horizon " + r2.ToString("0"));
            c.Cam.Use(CameraMod.Shot.Orbit); yield return new WaitForSeconds(1f); Vector3 g1 = cam.transform.position - h0; yield return new WaitForSeconds(1f); Vector3 g2 = cam.transform.position - h0; g1.y = g2.y = 0; log.LogInfo("NEW orbit turned " + Vector3.Angle(g1, g2).ToString("0") + " degrees in a second, distance " + g2.magnitude.ToString("0.0"));
            c.Cam.Timer(); yield return new WaitForSeconds(0.3f); log.LogInfo("NEW timer says " + c.Cam.Message); yield return new WaitForSeconds(4.2f); log.LogInfo("NEW timer photo " + c.Cam.Message);
            c.Cam.Use(CameraMod.Shot.Director); yield return new WaitForSeconds(0.6f); log.LogInfo("NEW director films " + c.Cam.TargetName);
            c.Cam.TestTab(); yield return new WaitForSeconds(0.4f); ScreenCapture.CaptureScreenshot(Path.Combine(dir, "n6-window.png")); yield return new WaitForSeconds(0.4f); c.Cam.TestTab();
            Plugin.CamTall.Value = true; yield return new WaitForSeconds(0.2f); c.Cam.StartTest(); yield return new WaitForSeconds(1.8f); log.LogInfo("NEW phone video size " + cam.targetTexture.width + "x" + cam.targetTexture.height); c.Cam.StopRecording(0); yield return new WaitForSeconds(2f); log.LogInfo("NEW phone video " + c.Cam.Message);
            Plugin.CamTall.Value = false; me.leftHand.overrideTarget = null; me.rightHand.overrideTarget = null; log.LogInfo("NEW done");
        }

        static IEnumerator Probe(Checker c, BepInEx.Logging.ManualLogSource log)
        {
            for (int n = 0; n < 60 && !PlayFab.PlayFabClientAPI.IsClientLoggedIn(); n++) yield return new WaitForSeconds(0.25f);
            string me = GorillaNetworking.PlayFabAuthenticator.instance.GetPlayFabPlayerId();
            log.LogInfo("PROBE logged in " + PlayFab.PlayFabClientAPI.IsClientLoggedIn() + ", own id known " + !string.IsNullOrEmpty(me) + ", game's own date set " + (GorillaNetworking.PlayFabAuthenticator.instance.GetPlayFabAccountCreationDate().Year > 2000));
            int left = 4;
            foreach (var who in new[] { me, "ABCDEF0123456789" })
            {
                string tag = who == me ? "own" : "made up id";
                PlayFab.PlayFabClientAPI.GetAccountInfo(new PlayFab.ClientModels.GetAccountInfoRequest { PlayFabId = who }, r => { left--; log.LogInfo("PROBE account " + tag + ": answered, date year " + (r.AccountInfo == null ? "none" : r.AccountInfo.Created.Year.ToString())); }, e => { left--; log.LogInfo("PROBE account " + tag + ": " + e.Error + " " + e.HttpCode + " " + e.ErrorMessage); });
                PlayFab.PlayFabClientAPI.GetPlayerProfile(new PlayFab.ClientModels.GetPlayerProfileRequest { PlayFabId = who, ProfileConstraints = new PlayFab.ClientModels.PlayerProfileViewConstraints { ShowCreated = true } }, r => { left--; log.LogInfo("PROBE profile " + tag + ": answered, date " + (r.PlayerProfile == null || r.PlayerProfile.Created == null ? "none" : "year " + r.PlayerProfile.Created.Value.Year)); }, e => { left--; log.LogInfo("PROBE profile " + tag + ": " + e.Error + " " + e.HttpCode + " " + e.ErrorMessage); });
            }
            for (int n = 0; n < 40 && left > 0; n++) yield return new WaitForSeconds(0.25f);
            var local = Photon.Pun.PhotonNetwork.LocalPlayer; log.LogInfo("PROBE photon id matches account id " + (local != null && local.UserId == me) + " connected " + Photon.Pun.PhotonNetwork.IsConnected + " photon id empty " + (local == null || string.IsNullOrEmpty(local.UserId)));
            var rig = GorillaTagger.Instance.offlineVRRig;
            var ages = HarmonyLib.AccessTools.FieldRefAccess<VRRig, System.Collections.Generic.Dictionary<string, int>>("_playerOwnedCosmeticsAge")(rig); int most = 0; foreach (var x in ages.Values) most = Mathf.Max(most, x); log.LogInfo("PROBE item ages " + ages.Count + ", has any age " + (most > 0));
            var mats = GorillaLocomotion.GTPlayer.Instance.materialData; var sb = new System.Text.StringBuilder(); for (int i = 0; i < mats.Count; i++) sb.Append(i).Append(' ').Append(mats[i].matName).Append('/').Append(mats[i].audio != null ? mats[i].audio.name + " " + mats[i].audio.length.ToString("0.00") : "-").Append("; "); log.LogInfo("PROBE sounds " + sb);
            Func<Transform, string> path = null; path = z => z == null || z == rig.transform ? "" : path(z.parent) + "/" + z.name;
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.activeInHierarchy || r == rig.bodyRenderer.faceRenderer) log.LogInfo("PROBE part " + r.GetType().Name + " " + path(r.transform) + " on " + r.enabled + "/" + r.gameObject.activeInHierarchy + " layer " + r.gameObject.layer + " mats " + r.sharedMaterials.Length + " size " + r.bounds.size.ToString("F2"));
            log.LogInfo("PROBE hand offset " + rig.leftHand.trackingPositionOffset.ToString("F3") + " " + rig.rightHand.trackingPositionOffset.ToString("F3") + " head-rig " + (rig.headMesh.transform.position - rig.transform.position).ToString("F3") + " max arm " + GorillaLocomotion.GTPlayer.Instance.maxArmLength);
            foreach (var s in new[] { "Universal Render Pipeline/Lit", "Hidden/Universal Render Pipeline/UberPost", "Hidden/Universal/CoreBlit", "Hidden/BlitCopy" }) log.LogInfo("PROBE shader " + s + " " + (Shader.Find(s) != null));
            log.LogInfo("PROBE done");
        }

        public static IEnumerator Run(Checker c)
        {
            dir = Path.Combine(Plugin.DataFolder, "selftest"); Directory.CreateDirectory(dir);
            var log = Plugin.Log;
            log.LogInfo("TEST shader=" + Ui.Solid.name + " urpUnlit=" + (Shader.Find("Universal Render Pipeline/Unlit") != null) + " arm=" + GorillaLocomotion.GTPlayer.Instance.maxArmLength + " rate=" + AudioSettings.outputSampleRate + " head=" + Camera.main.transform.position + " cap=" + c.Lobby.SpeedCap);
            if (Environment.GetEnvironmentVariable("FOZZY_LOOK") == "bypass") { yield return new WaitForSeconds(3f); Plugin.MotionChecks.Value = true; if (Environment.GetEnvironmentVariable("FOZZY_MENU") != "1") try { MoveTest(c, log); } catch (Exception e) { log.LogError("LOOK moves failed " + e); } yield return DetectorTest(c, log); log.LogInfo("LOOK done"); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_FLY") == "1") { yield return FlyTest(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_SHADE") == "1") { yield return Shade(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_REC") == "1") { yield return Rec(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_LOOK") != null) { yield return Look(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_SITE") == "1") { yield return Site(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_NEW") == "1") { yield return Fresh(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_PROBE") == "1") { yield return Probe(c, log); Application.Quit(); yield break; }
            if (Environment.GetEnvironmentVariable("FOZZY_PERF") == "1") { yield return Perf(c, log); Application.Quit(); yield break; }
            string theme = Plugin.Theme.Value; float smooth = Plugin.CamSmooth.Value;
            rt = new RenderTexture(1000, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var go = new GameObject("TestEye"); UnityEngine.Object.DontDestroyOnLoad(go);
            eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.fieldOfView = 50; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask;
            eye.gameObject.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            var me = GorillaTagger.Instance.offlineVRRig;
            var a = Fake("BOB", me, "iisStupidMenu", "Seralyth NetworkMenu", "GrateVersion", "someNewMenu");
            c.Lobby.Present.Add(a); c.Lobby.Present.Add(Fake("MONKE", null)); c.Lobby.Present.Add(Fake("LEMON", null, "y u lookin in here weirdo"));
            var hm = Camera.main.transform;
            Hand = new GameObject("TestHand").transform;
            Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hm.forward, Vector3.up));
            Hand.position = hm.position + level * new Vector3(-0.20f, -0.22f, 0.50f);
            Hand.rotation = level;
            GorillaTagger.Instance.offlineVRRig.leftHand.overrideTarget = Hand;
            c.View.Show(true);
            var root = c.View.Root.transform; var mid = new Vector3(0.045f, 0f, 0);
            Plugin.Theme.Value = "Purple";
            for (int n = 0; n < 40 && !c.Cam.Shown; n++) yield return new WaitForSeconds(0.1f);
            log.LogInfo("TEST camera spawned " + c.Cam.Shown);
            foreach (var x in UnityEngine.Object.FindObjectsByType<GorillaComputerTerminal>(FindObjectsSortMode.None)) log.LogInfo("TEST terminal " + x.name + " " + x.transform.position + " mesh " + (x.monitorMesh != null ? x.monitorMesh.bounds.ToString() : "none") + " text " + (x.myScreenText != null ? x.myScreenText.transform.position.ToString() : "none"));
            { var ks = UnityEngine.Object.FindObjectsByType<GorillaNetworking.GorillaKeyboardButton>(FindObjectsSortMode.None); log.LogInfo("TEST keys " + ks.Length + (ks.Length > 0 ? " first " + ks[0].transform.position : "")); }
            if (c.Cam.Shown)
            {
                var cm = GameObject.Find("FozzyCamera").transform; var spot = new GameObject("TestSpot").transform; spot.SetPositionAndRotation(cm.position, cm.rotation);
                yield return new WaitForSeconds(0.2f);
                yield return Shot(spot, "s1-computer", 0, 8, 1.5f, new Vector3(0.5f, 0, 0)); yield return Shot(spot, "s2-computer-angle", 25, 20, 1.6f, new Vector3(0.4f, 0, 0));
                c.Cam.Toggle(); log.LogInfo("TEST toggled off, shown " + c.Cam.Shown); c.Cam.Toggle(); log.LogInfo("TEST toggled on, shown " + c.Cam.Shown); c.Cam.Toggle();
            }
            if (Environment.GetEnvironmentVariable("FOZZY_QUICK") == "1")
            {
                c.Pages.OpenPlayer(a); yield return new WaitForSeconds(0.7f);
                for (int i = 0; i < 3; i++) { eye.transform.SetPositionAndRotation(hm.position, level); yield return null; }
                var hd = new GameObject("TestHead2").transform; hd.SetPositionAndRotation(hm.position, level);
                eye.fieldOfView = 80; yield return Shot(hd, "10-held-from-your-eyes", 0, 18, 0f, Vector3.zero);
                {
                    log.LogInfo("TEST signs " + c.Signs.Count + " board " + (c.Signs.Board != null));
                    if (c.Signs.Board != null)
                    {
                        eye.fieldOfView = 60;
                        yield return Shot(c.Signs.Board, "b1-board", 0, 0, 1.7f / c.Signs.Board.lossyScale.x, Vector3.up * 130);
                        yield return Shot(hd, "b2-room", -10, 0, 0f, new Vector3(0, 0, 0)); yield return Shot(hd, "b3-room", 90, 5, 0f, Vector3.zero); yield return Shot(hd, "b4-room", 180, 5, 0f, Vector3.zero); yield return Shot(hd, "b5-room", -90, 5, 0f, Vector3.zero);
                        Plugin.PurpleSigns.Value = false; Plugin.UpdateBoard.Value = false; yield return new WaitForSeconds(0.8f);
                        foreach (var x in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name.StartsWith("COCBody") || x.name.StartsWith("CodeOfConductH") || x.name.StartsWith("FozzyBoard")) log.LogInfo("TEST off: " + x.name + " active " + x.gameObject.activeInHierarchy + " drawn " + x.renderer.enabled + " color " + x.color + " at " + x.transform.position + " " + x.alignment + " " + x.text.Length);
                        yield return Shot(c.Signs.Board, "b6-off", 0, 0, 1.7f / c.Signs.Board.lossyScale.x, Vector3.up * 130);
                        Plugin.PurpleSigns.Value = true; Plugin.UpdateBoard.Value = true; yield return new WaitForSeconds(0.8f);
                    }
                    var sb = new System.Text.StringBuilder();
                    Func<Transform, string> path = null; path = z => z.parent == null ? z.name : path(z.parent) + "/" + z.name;
                    foreach (var x in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
                        sb.Append("TEXT ").Append(x.GetType().Name).Append(" | ").Append(path(x.transform)).Append(" | ").Append(x.transform.position).Append(" | ").Append(x.rectTransform.rect.size).Append(" sc ").Append(x.transform.lossyScale).Append(" fs ").Append(x.fontSize).Append(" | ").Append((x.text ?? "").Length > 60 ? x.text.Substring(0, 60).Replace((char)10, (char)47) : (x.text ?? "").Replace((char)10, (char)47)).Append((char)10);
                    foreach (var x in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    {
                        string n = x.name.ToLowerInvariant();
                        if (n.Contains("board") || n.Contains("sign") || n.Contains("motd") || n.Contains("coc") || n.Contains("conduct") || n.Contains("monitor") || n.Contains("screen"))
                        { sb.Append("MESH ").Append(path(x.transform)).Append(" | ").Append(x.bounds).Append(" | static ").Append(x.isPartOfStaticBatch).Append(" | "); foreach (var mm in x.sharedMaterials) sb.Append(mm == null ? "null" : mm.name + " (" + mm.shader.name + ")").Append("; "); sb.Append((char)10); }
                    }
                    File.WriteAllText(Path.Combine(dir, "signs.txt"), sb.ToString());
                }
                log.LogInfo("TEST quick done"); Application.Quit(); yield break;
            }
            c.Pages.TestGo("Detections"); yield return new WaitForSeconds(0.7f); yield return Shot(root, "1-detections", 0, 0, 0.62f, mid);
            c.Pages.OpenPlayer(a); yield return new WaitForSeconds(0.7f); yield return Shot(root, "2-player", 0, 0, 0.72f, mid + Vector3.up * 0.04f); yield return Shot(root, "3-player-angle", 32, 14, 0.66f, mid);
            for (int i = 0; i < 3; i++) { eye.transform.SetPositionAndRotation(hm.position, level); yield return null; }
            var head = new GameObject("TestHead").transform; head.SetPositionAndRotation(hm.position, level);
            eye.fieldOfView = 80; yield return Shot(head, "10-held-from-your-eyes", 0, 18, 0f, Vector3.zero);
            Hand.rotation = level * Quaternion.Euler(-35f, 0, 0); yield return new WaitForSeconds(0.2f); yield return Shot(head, "14-hand-tilted-up", 0, 18, 0f, Vector3.zero);
            Hand.rotation = level * Quaternion.Euler(0, 0, 35f); yield return new WaitForSeconds(0.2f); yield return Shot(head, "15-hand-rolled", 0, 18, 0f, Vector3.zero);
            Hand.rotation = level; yield return new WaitForSeconds(0.2f);
            { var h = GorillaTagger.Instance.offlineVRRig.leftHandTransform; var q = Quaternion.Inverse(Quaternion.LookRotation(-Hand.up, Hand.forward));
              foreach (var x in h.GetComponentsInChildren<Transform>()) if (x.name.IndexOf(".L", StringComparison.OrdinalIgnoreCase) >= 0) log.LogInfo("TEST bone " + x.name + " " + (q * (x.position - Hand.position)).ToString("F3")); }
            eye.fieldOfView = 50; yield return Shot(root, "11-palm-close", 0, 0, 0.45f, new Vector3(-0.13f, 0, 0)); yield return Shot(root, "12-palm-side", 50, 20, 0.5f, new Vector3(-0.1f, 0, 0)); yield return Shot(root, "13-palm-behind", -60, 10, 0.5f, new Vector3(-0.1f, 0, 0)); eye.fieldOfView = 50;
            Plugin.Theme.Value = "Pink"; c.Pages.TestGo("Settings"); yield return new WaitForSeconds(0.7f); yield return Shot(root, "4-settings-pink", -25, 10, 0.62f, mid);
            Plugin.Theme.Value = "Teal"; c.Pages.TestGo("Customize"); yield return new WaitForSeconds(0.7f); yield return Shot(root, "5-customize-teal", 0, 0, 0.62f, mid);
            Plugin.Theme.Value = theme; c.Pages.TestGo("Camera"); c.Cam.Show(); yield return new WaitForSeconds(0.7f); yield return Shot(root, "6-camera-page", 0, 0, 0.62f, mid);
            c.Pages.OpenPlayer(a); c.Spectator.Cycle(a); yield return new WaitForSeconds(0.7f); yield return Shot(root, "7-spectate", 0, 0, 0.85f, mid + Vector3.up * 0.08f); c.Spectator.Stop();
            c.View.Show(false);
            var m = GameObject.Find("FozzyCamera").transform;
            m.position = hm.position + level * new Vector3(0, 0, 1.1f); m.rotation = level;
            yield return new WaitForSeconds(0.4f);
            yield return Shot(m, "c1-camera", 0, 0, 0.5f, Vector3.zero); yield return Shot(m, "c2-camera-angle", 28, 12, 0.5f, Vector3.zero); yield return Shot(m, "c3-camera-back", 200, 10, 0.5f, Vector3.zero);
            c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.4f); yield return Shot(m, "c4-misc", 0, 0, 0.42f, Vector3.zero);
            c.Cam.TestPress("MORE"); yield return new WaitForSeconds(0.4f); yield return Shot(m, "c5-misc2", 0, 0, 0.42f, Vector3.zero); c.Cam.TestPress("MORE");
            foreach (CameraMod.Shot s in Enum.GetValues(typeof(CameraMod.Shot)))
            {
                c.Cam.Use(s); if (s == CameraMod.Shot.Spectate) c.Cam.ToggleGreen();
                yield return new WaitForSeconds(0.8f); c.Cam.Photo(); yield return new WaitForSeconds(0.35f);
                log.LogInfo("TEST view " + s + ": " + c.Cam.Message);
            }
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            bool rib = Application.runInBackground; Application.runInBackground = true;
            var kb = InputSystem.AddDevice<Keyboard>(); kb.MakeCurrent(); yield return null; Vector3 at = c.Cam.TestPos;
            log.LogInfo("TEST input: update " + InputSystem.settings.updateMode + ", focused " + Application.isFocused + ", ran in background " + rib + ", keyboard on " + kb.enabled + ", devices " + InputSystem.devices.Count);
            InputSystem.QueueStateEvent(kb, new KeyboardState(UnityEngine.InputSystem.Key.W)); yield return new WaitForSeconds(0.4f); log.LogInfo("TEST W down on test keyboard " + kb.wKey.isPressed + ", current is test keyboard " + (Keyboard.current == kb)); InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return new WaitForSeconds(0.1f); log.LogInfo("TEST freecam keyboard moved " + Vector3.Distance(at, c.Cam.TestPos).ToString("0.00")); at = c.Cam.TestPos;
            var pad = InputSystem.AddDevice<Gamepad>(); InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1, 0) }); yield return new WaitForSeconds(0.4f); InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(0.1f); log.LogInfo("TEST freecam gamepad moved " + Vector3.Distance(at, c.Cam.TestPos).ToString("0.00")); InputSystem.RemoveDevice(pad);
            InputSystem.QueueStateEvent(kb, new KeyboardState(UnityEngine.InputSystem.Key.Tab)); yield return new WaitForSeconds(0.2f); InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return new WaitForSeconds(0.1f);
            log.LogInfo("TEST tab opened " + c.Cam.TestOpen + ", test keyboard current " + (Keyboard.current == kb));
            for (int n = 0; n < 8; n++) { bool was = c.Cam.TestOpen; kb.MakeCurrent(); InputSystem.QueueStateEvent(kb, new KeyboardState(UnityEngine.InputSystem.Key.Tab)); yield return null; yield return null; bool cur = Keyboard.current == kb, isDown = kb.tabKey.isPressed; yield return new WaitForSeconds(0.1f); InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return new WaitForSeconds(0.1f); log.LogInfo("TEST tab " + n + (was != c.Cam.TestOpen ? " worked" : " MISSED") + ", current " + cur + ", down " + isDown); } if (c.Cam.TestOpen) c.Cam.TestTab();
            c.Cam.TestTip = "FPV"; yield return new WaitForSeconds(0.5f); c.Cam.TestTip = null; log.LogInfo("TEST touched FPV, view is " + c.Cam.Mode);
            c.Cam.TestTab(); yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c6-pc-window.png")); yield return new WaitForSeconds(0.5f);
            c.Cam.StartTest(); Plugin.Theme.Value = "Teal"; yield return new WaitForSeconds(1f); ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c7-pc-window-recording.png")); yield return new WaitForSeconds(0.5f); c.Cam.StopRecording(0);
            { var ms = InputSystem.AddDevice<Mouse>(); ms.MakeCurrent(); float k = Mathf.Clamp(Screen.height / 900f, 0.6f, 2.4f); float fov = Plugin.CamFov.Value;
              Func<float, float, Vector2> pt = (px, py) => new Vector2((24 + px) * k, Screen.height - (44 + py) * k);
              InputSystem.QueueStateEvent(ms, new MouseState { position = pt(139, 76) }.WithButton(MouseButton.Left)); yield return new WaitForSeconds(0.2f); InputSystem.QueueStateEvent(ms, new MouseState { position = pt(139, 76) }); yield return new WaitForSeconds(0.2f);
              log.LogInfo("TEST clicked view 1, view is " + c.Cam.Mode);
              InputSystem.QueueStateEvent(ms, new MouseState { position = pt(240, 472) }.WithButton(MouseButton.Left)); yield return new WaitForSeconds(0.1f); InputSystem.QueueStateEvent(ms, new MouseState { position = pt(340, 472) }.WithButton(MouseButton.Left)); yield return new WaitForSeconds(0.2f); InputSystem.QueueStateEvent(ms, new MouseState { position = pt(340, 472) }); yield return new WaitForSeconds(0.2f);
              log.LogInfo("TEST dragged FOV " + fov + " to " + Plugin.CamFov.Value); Plugin.CamFov.Value = fov; InputSystem.RemoveDevice(ms); } c.Cam.TestTab();
            c.Cam.StartTest(); yield return new WaitForSeconds(2.5f); c.Cam.StopRecording(0); yield return new WaitForSeconds(1.5f);
            log.LogInfo("TEST camera: " + c.Cam.Message);
            Plugin.Theme.Value = theme;
            log.LogInfo("TEST done");            Application.Quit();
        }
    }
}
#endif