using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace FozzysModChecker
{
    public sealed class Counter
    {
        const string Home = "";
        const float Every = 300f, Retry = 90f, Stale = 960f;
        readonly string visit = Guid.NewGuid().ToString("N");
        UnityWebRequest call;
        float next, heard = -1f;
        int people;

        public string Line
        {
            get
            {
                if (heard < 0f || Time.realtimeSinceStartup - heard > Stale) return "";
                return CounterText.Line(people);
            }
        }

        public void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (call != null)
            {
                if (!call.isDone) return;
                int n;
                bool ok = call.result == UnityWebRequest.Result.Success && CounterText.Read(call.downloadHandler.text, out n) && Set(n, now);
                call.Dispose();
                call = null;
                next = now + (ok ? Every : Retry);
                return;
            }
            if (!Plugin.UserCounter.Value) { heard = -1f; return; }
            if (now < next) return;
            string to = CounterText.Address(Plugin.CounterUrl.Value, Home);
            if (to == null) { next = now + Retry; return; }
            call = new UnityWebRequest(to, "POST", new DownloadHandlerBuffer(), new UploadHandlerRaw(Encoding.ASCII.GetBytes(visit)) { contentType = "text/plain" });
            call.timeout = 10;
            call.redirectLimit = 0;
            call.SendWebRequest();
        }

        bool Set(int n, float now) { people = n; heard = now; return true; }
    }
}