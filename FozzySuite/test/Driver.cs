// Test helper only. It is never part of a release.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FozzyTest
{
    [BepInPlugin("com.fozzy.testdriver", "Fozzy Test Driver", "1.0.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        void Awake() { if (Environment.GetEnvironmentVariable("FOZZY_SCRIPT") == null) return; var go = new GameObject("FozzyTestDriver") { hideFlags = HideFlags.HideAndDontSave }; DontDestroyOnLoad(go); go.AddComponent<Driver>().Log = Logger; }
    }

    public sealed class Driver : MonoBehaviour
    {
        internal BepInEx.Logging.ManualLogSource Log; string dir; Camera eye; RenderTexture rt; Transform pose; int errors;
        static Dictionary<string, object> Bus { get { return AppDomain.CurrentDomain.GetData("fozzy.suite.v1") as Dictionary<string, object>; } }
        static T Get<T>(string k) where T : class { object o; return Bus != null && Bus.TryGetValue(k, out o) ? o as T : null; }
        void Say(string s) { Log.LogInfo("TEST " + s); }

        IEnumerator Start()
        {
            dir = Environment.GetEnvironmentVariable("FOZZY_OUT"); Directory.CreateDirectory(dir); Application.logMessageReceived += (m, s, t) => { if ((t == LogType.Exception || t == LogType.Error) && (s.Contains("Fozzy") || m.Contains("Fozzy"))) { errors++; if (errors < 20) Log.LogError("TEST game error " + m + "\n" + s); } };
            StartCoroutine(GiveUp()); float began = Time.realtimeSinceStartup;
            while (!GorillaTagger.hasInstance || !GorillaLocomotion.GTPlayer.hasInstance || Camera.main == null || Get<string>("host") == null || Get<Func<string>>("test.state") == null) { if (Time.realtimeSinceStartup - began > 60) { Say("FAIL nothing became the host"); Application.Quit(); yield break; } yield return null; }
            yield return new WaitForSecondsRealtime(3f); yield return Flat();
            var h = Camera.main.transform; pose = new GameObject("TestPose").transform; pose.SetPositionAndRotation(h.position + h.forward * 0.55f, Quaternion.LookRotation(h.forward)); Get<Action<Transform>>("test.pose")(pose);
            rt = new RenderTexture(1000, 1000, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; var go = new GameObject("TestEye"); eye = go.AddComponent<Camera>(); eye.enabled = false; eye.targetTexture = rt; eye.nearClipPlane = 0.02f; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.cullingMask = Camera.main.cullingMask; go.AddComponent<UniversalAdditionalCameraData>().allowXRRendering = false;
            Say("host " + Get<string>("host") + ", ready after " + (Time.realtimeSinceStartup - began).ToString("0.0") + "s");
            foreach (var raw in File.ReadAllLines(Environment.GetEnvironmentVariable("FOZZY_SCRIPT"))) { string line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue; int s = line.IndexOf(' '); string cmd = s < 0 ? line : line.Substring(0, s), arg = s < 0 ? "" : line.Substring(s + 1).Trim(); yield return Do(cmd, arg); }
            Say("done, game errors " + errors); yield return new WaitForSecondsRealtime(0.5f); Application.Quit();
        }
        IEnumerator GiveUp() { yield return new WaitForSecondsRealtime(240); Say("FAIL took too long"); Application.Quit(); }

        IEnumerator Do(string cmd, string arg)
        {
            bool bad = false; string show = null;
            try
            {
                switch (cmd)
                {
                    case "menu": Get<Action<bool>>("menu.show")(arg == "on"); break;
                    case "button": Get<Action<string>>("test.button")(arg); break;
                    case "page": { var a = arg.Split('/'); Get<Action<string, string>>("menu.page")(a[0], a.Length > 1 ? a[1] : null); break; }
                    case "touch": if (!Get<Func<string, bool>>("test.touch")(arg)) Say("FAIL no button " + arg); break;
                    case "untouch": Get<Func<string, bool>>("test.touch")(null); break;
                    case "mod": { var a = arg.Split(new[] { ' ' }, 2); foreach (var m in Get<List<Dictionary<string, object>>>("mods")) if ((string)m["id"] == a[0]) ((Action<string>)m["test"])(a[1]); break; }
                    case "deck": Bus["desk"] = arg == "on" ? "columns" : null; if (arg != "on") Bus.Remove("desk"); break;
                    case "deckopen": { var a = arg.Split('/'); Get<Action<string, string>>("test.deckopen")(a[0], a[1]); break; }
                    case "deckfind": Get<Action<string>>("test.deckfind")(arg); break;
                    case "state": Say("state " + arg + ": " + Get<Func<string>>("test.state")()); break;
                    case "set": { var a = arg.Split(new[] { ' ' }, 2); Get<Action<string, string>>("test.set")(a[0], a.Length > 1 ? a[1] : null); break; }
                    case "checker": { Type t = null; foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var c = a.GetType("FozzysModChecker.Checker"); if (c != null && c.GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null) != null) t = c; } var v = t.GetField("View", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(t.GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null)); if (arg == "ask") Say("checker menu open " + v.GetType().GetProperty("Visible").GetValue(v, null)); else v.GetType().GetMethod("Show").Invoke(v, new object[] { arg == "on" }); break; }
                    case "pages": All(); break;
                    case "say": Say("== " + arg); break;
                }
            }
            catch (Exception e) { bad = true; show = (e.InnerException ?? e).ToString(); }
            if (bad) Say("FAIL " + cmd + " " + arg + ": " + show);
            if (cmd == "wait") yield return new WaitForSecondsRealtime(float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture)); else if (cmd == "shot") yield return Shot(arg); else if (cmd == "screen") { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, arg + ".png"), ImageConversion.EncodeToPNG(t)); Destroy(t); } else if (cmd == "perf") yield return Perf(arg); else { yield return null; yield return null; }
        }

        // Opens every page of every mod, sub pages included, by following the page links it can press.
        void All()
        {
            foreach (var m in Get<List<Dictionary<string, object>>>("mods"))
            {
                var draw = (Func<string, object[]>)m["page"]; var tabs = (string[])m["tabs"]; var todo = new Queue<string>(); var seen = new HashSet<string>(); for (int i = 0; i < tabs.Length; i += 2) todo.Enqueue(tabs[i]); int rows = 0; string open = null; Bus["nav"] = (Action<string>)(x => open = x);
                while (todo.Count > 0 && seen.Count < 80)
                {
                    string page = todo.Dequeue(); if (!seen.Add(page)) continue; object[] p; try { p = draw(page); } catch (Exception e) { Say("FAIL " + m["id"] + "/" + page + ": " + e); continue; }
                    var l = (List<object[]>)p[4]; rows += l.Count; if (l.Count == 0 && ((string)p[1]).Length == 0) Say("EMPTY page " + m["id"] + "/" + page);
                    foreach (var r in l) { var press = r[3] as Action; if (press == null || press.Target == null) continue; var f = press.Target.GetType().GetField("page"); if (f == null || f.FieldType != typeof(string) || press.Target.GetType().GetField("status") != null) continue; open = null; try { press(); } catch (Exception) { } if (open != null) todo.Enqueue(open); }
                }
                Say(m["id"] + ": " + seen.Count + " pages, " + rows + " rows: " + string.Join(", ", new List<string>(seen).ToArray()));
            }
        }
        IEnumerator Shot(string arg)
        {
            var a = arg.Split(' '); bool head = a.Length > 1 && a[1] == "head"; Transform at = head ? Camera.main.transform : a.Length > 1 ? (GameObject.Find(a[1]) != null ? GameObject.Find(a[1]).transform : pose) : pose; float far = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : head ? 0f : 0.42f; eye.fieldOfView = head ? 85 : 50; eye.transform.rotation = at.rotation; eye.transform.position = at.position - at.forward * far; yield return new WaitForSecondsRealtime(0.5f);
            for (int i = 0; i < 2; i++) { eye.enabled = true; yield return new WaitForEndOfFrame(); } eye.enabled = false; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(dir, a[0] + ".png"), ImageConversion.EncodeToPNG(t)); Destroy(t);
        }
        IEnumerator Perf(string name) { yield return new WaitForSecondsRealtime(0.5f); var ms = new List<float>(); float end = Time.realtimeSinceStartup + 3; while (Time.realtimeSinceStartup < end) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000); } float sum = 0; foreach (var m in ms) sum += m; ms.Sort(); Say("PERF " + name + " average " + (sum / ms.Count).ToString("0.00") + " ms, slowest 5% " + ms[(int)(ms.Count * 0.95f)].ToString("0.00")); }
        IEnumerator Flat()
        {
            if (UnityEngine.XR.XRSettings.isDeviceActive) { var kind = Type.GetType("UnityEngine.XR.Management.XRGeneralSettings, Unity.XR.Management"); var all = kind.GetProperty("Instance").GetValue(null); var man = all.GetType().GetProperty("Manager").GetValue(all); man.GetType().GetMethod("StopSubsystems").Invoke(man, null); man.GetType().GetMethod("DeinitializeLoader").Invoke(man, null); yield return new WaitForSecondsRealtime(0.5f); }
            foreach (var d in Camera.main.GetComponents<MonoBehaviour>()) if (d.GetType().Name.Contains("Tracked")) d.enabled = false; Camera.main.transform.localPosition = Vector3.zero; Camera.main.transform.localRotation = Quaternion.identity; foreach (var b in GorillaLocomotion.GTPlayer.Instance.GetComponentsInChildren<Rigidbody>()) b.isKinematic = true; yield return new WaitForSecondsRealtime(0.5f);
        }
    }
}
