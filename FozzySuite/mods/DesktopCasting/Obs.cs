using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Fozzy
{
    // Talks to OBS Studio 28 or newer through the WebSocket server that is built into it.
    internal sealed class Obs
    {
        public static readonly Opt<string> Address = new Opt<string>("cast.obs.address", "127.0.0.1:4455"); public static readonly Opt<bool> Auto = new Opt<bool>("cast.obs.auto", false);
        public volatile string State = "Not connected"; public volatile bool Ready, Recording, Streaming; public string Scene = ""; public readonly List<string> Scenes = new List<string>(); public string LastFile = "";
        ClientWebSocket socket; CancellationTokenSource stop; int number; readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1); readonly Dictionary<string, string> asked = new Dictionary<string, string>();

        static string Hash(string s) { using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(s))); }
        internal static string Auth(string password, string salt, string challenge) { return Hash(Hash(password + salt) + challenge); }

        public void Connect()
        {
            Close(); string where = Address.V.Trim(), secret = Suite.Get("secret.obs"); if (where.IndexOf("://", StringComparison.Ordinal) < 0) where = "ws://" + where; Uri u; if (!Uri.TryCreate(where, UriKind.Absolute, out u)) { State = "That address is not valid"; return; }
            stop = new CancellationTokenSource(); var t = stop; State = "Connecting"; Task.Run(() => Talk(u, secret, t));
        }
        public void Close() { var s = stop; stop = null; Ready = false; if (s != null) try { s.Cancel(); } catch (Exception) { } State = "Not connected"; Recording = Streaming = false; }

        async Task Talk(Uri where, string password, CancellationTokenSource mine)
        {
            string end = "Disconnected";
            try
            {
                using (var ws = new ClientWebSocket())
                {
                    socket = ws; using (var limit = CancellationTokenSource.CreateLinkedTokenSource(mine.Token)) { limit.CancelAfter(6000); await ws.ConnectAsync(where, limit.Token).ConfigureAwait(false); }
                    var buffer = new byte[16384]; var all = new MemoryStream();
                    while (ws.State == WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), mine.Token).ConfigureAwait(false);
                        if (r.MessageType == WebSocketMessageType.Close) { end = (int?)ws.CloseStatus == 4009 ? "Wrong OBS password" : "OBS closed the connection"; break; }
                        all.Write(buffer, 0, r.Count); if (all.Length > 8000000) { end = "OBS sent too much"; break; } if (!r.EndOfMessage) continue;
                        string text = Encoding.UTF8.GetString(all.ToArray()); all.SetLength(0); await Read(ws, JObject.Parse(text), password, mine.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) { end = mine.IsCancellationRequested ? "Not connected" : "OBS did not answer"; }
            catch (Exception e) { var x = e; while (x.InnerException != null) x = x.InnerException; end = x.Message.IndexOf("4009", StringComparison.Ordinal) >= 0 ? "Wrong OBS password" : "Could not reach OBS"; string why = x.Message; Suite.Main(() => Suite.Log.LogInfo("OBS: " + why)); }
            if (stop == mine || stop == null) { Ready = false; Recording = Streaming = false; State = end; }
        }

        async Task Read(ClientWebSocket ws, JObject o, string password, CancellationToken t)
        {
            int op = (int)o["op"]; var d = o["d"] as JObject; if (d == null) return;
            if (op == 0)
            {
                var id = new JObject { ["rpcVersion"] = 1, ["eventSubscriptions"] = 1 | 4 | 64 }; var a = d["authentication"]; if (a != null) { if (password.Length == 0) State = "OBS wants a password"; id["authentication"] = Auth(password, (string)a["salt"], (string)a["challenge"]); }
                await Send(ws, new JObject { ["op"] = 1, ["d"] = id }, t).ConfigureAwait(false);
            }
            else if (op == 2) { Ready = true; State = "Connected"; Ask("GetSceneList"); Ask("GetRecordStatus"); Ask("GetStreamStatus"); }
            else if (op == 5) Suite.Main(() => Event((string)d["eventType"], d["eventData"] as JObject));
            else if (op == 7) Suite.Main(() => Answer(d));
        }
        void Event(string kind, JObject e)
        {
            if (e == null) return;
            if (kind == "RecordStateChanged") { bool was = Recording; Recording = (bool)e["outputActive"]; string f = (string)e["outputPath"]; if (!string.IsNullOrEmpty(f)) LastFile = Path.GetFileName(f); if (was != Recording) Suite.Say(Recording ? "OBS is recording" : "OBS stopped recording", Ui.Green); }
            else if (kind == "StreamStateChanged") { bool was = Streaming; Streaming = (bool)e["outputActive"]; if (was != Streaming) Suite.Say(Streaming ? "You are live" : "Stream ended", Ui.Green); }
            else if (kind == "CurrentProgramSceneChanged") Scene = (string)e["sceneName"];
            else if (kind == "SceneListChanged") Ask("GetSceneList");
        }
        void Answer(JObject d)
        {
            string kind = (string)d["requestType"]; var s = d["requestStatus"]; var r = d["responseData"] as JObject;
            if (s != null && !(bool)s["result"]) { Suite.Say("OBS: " + Suite.Safe((string)s["comment"] ?? "error " + s["code"], 50), Ui.Red); return; } if (r == null) return;
            if (kind == "GetSceneList") { Scenes.Clear(); foreach (var x in (JArray)r["scenes"]) Scenes.Insert(0, (string)x["sceneName"]); Scene = (string)r["currentProgramSceneName"] ?? ""; } else if (kind == "GetRecordStatus") Recording = (bool)r["outputActive"]; else if (kind == "GetStreamStatus") Streaming = (bool)r["outputActive"];
        }
        public void Ask(string request, JObject data = null)
        {
            var ws = socket; var s = stop; if (!Ready || ws == null || s == null) { Suite.Say("Connect to OBS first", Ui.Yellow); return; }
            var d = new JObject { ["requestType"] = request, ["requestId"] = "f" + ++number }; if (data != null) d["requestData"] = data; var t = s.Token;
            Task.Run(async () => { try { await Send(ws, new JObject { ["op"] = 6, ["d"] = d }, t).ConfigureAwait(false); } catch (Exception) { } });
        }
        async Task Send(ClientWebSocket ws, JObject o, CancellationToken t) { var b = Encoding.UTF8.GetBytes(o.ToString(Newtonsoft.Json.Formatting.None)); await gate.WaitAsync(t).ConfigureAwait(false); try { await ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, t).ConfigureAwait(false); } finally { gate.Release(); } }

        public void Draw(Page p)
        {
            p.Heading = "OBS"; p.Note(State + (LastFile.Length > 0 ? "\nLast file: " + Suite.Safe(LastFile, 32) : ""), 1);
            if (!Ready) p.Button("Connect", "", Connect); else { p.Lit(Recording ? "Stop OBS recording" : "Start OBS recording", "", Recording, () => Ask(Recording ? "StopRecord" : "StartRecord")); p.Lit(Streaming ? "End stream" : "Go live", Streaming ? "Live" : "Uses your OBS settings", Streaming, () => Ask(Streaming ? "StopStream" : "StartStream")); foreach (var s in Scenes) { string n = s; p.Lit("Scene: " + Suite.Safe(n, 22), "", n == Scene, () => Ask("SetCurrentProgramScene", new JObject { ["sceneName"] = n })); } p.Button("Disconnect", "", Close); }
            p.Ask("Address", Address.V, "OBS address and port", Address.V, s => Address.V = s); p.Ask("Password", Suite.Get("secret.obs").Length == 0 ? "Not set" : "Saved", "OBS WebSocket password", "", s => Suite.Put("secret.obs", s.Length == 0 ? null : s), true); p.Toggle("Connect by itself", Auto); p.Go("Back", "", "Stream");
        }
    }
}
