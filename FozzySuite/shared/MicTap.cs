using System;
using System.Reflection;
using GorillaTag.Audio;
using HarmonyLib;
using Photon.Voice.Unity;
using UnityEngine;

namespace Fozzy
{
    internal sealed class MicTap
    {
        static readonly FieldInfo Source = AccessTools.Field(typeof(Recorder), "inputSource"), GameClip = AccessTools.Field(typeof(MicWrapper), "mic"), GameDevice = AccessTools.Field(typeof(MicWrapper), "device"),
            LoneClip = AccessTools.Field(typeof(GorillaSpeakerLoudness), "offlineMic"), LoneDevice = AccessTools.Field(typeof(GorillaSpeakerLoudness), "offlineMicDevice");
        static readonly MethodInfo Preferred = AccessTools.Method(typeof(GTRecorder), "GetPreferredUnityMicDevice", new[] { typeof(string) });

        static readonly FieldInfo RigVoice = AccessTools.GetDeclaredFields(typeof(VRRig)).Find(f => f.FieldType == typeof(GorillaSpeakerLoudness));
        GorillaSpeakerLoudness lone;
        AudioClip own, current, shared;
        string ownDevice, sharedDevice;
        int last;
        float missing;
        float[] block;
        public string From = "none";
        public float Loudest;
        public int Blocks;

        public void Begin()
        {
            current = shared = null; missing = 0; Loudest = 0; Blocks = 0; From = "none";
            var rig = GorillaTagger.Instance.offlineVRRig;
            lone = RigVoice != null ? RigVoice.GetValue(rig) as GorillaSpeakerLoudness : null;
            if (lone == null) lone = rig.GetComponentInParent<GorillaSpeakerLoudness>();
            if (lone == null) lone = rig.GetComponentInChildren<GorillaSpeakerLoudness>(true);
        }

#if SELFTEST
        public string State()
        {
            string s = ""; foreach (var d in Microphone.devices) s += d + (Microphone.IsRecording(d) ? " [recording]" : "") + "; ";
            var r = GorillaTagger.Instance.myRecorder; string x; var f = Find(out x);
            return s + "| recorder " + (r != null) + " source " + (r != null ? Source.GetValue(r) : null) + " | lone " + (lone != null) + " clip " + (lone != null ? LoneClip.GetValue(lone) : null) + " device " + (lone != null ? LoneDevice.GetValue(lone) : null) + " | using " + From + " " + x + " | own " + own + " " + ownDevice + " | clips " + string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(Resources.FindObjectsOfTypeAll<AudioClip>(), k => k.name.Contains("icrophone")), k => k.name + k.frequency));
        }
#endif

        public void End()
        {
            if (own != null)
            {
                if (current == own) Microphone.End(ownDevice);
                UnityEngine.Object.Destroy(own);
            }
            own = current = shared = null;
        }

        static bool Works(AudioClip clip, string device) { return clip != null && clip.channels > 0 && Microphone.IsRecording(device); }

        AudioClip Find(out string device)
        {
            var recorder = GorillaTagger.Instance.myRecorder;
            var mic = recorder != null ? Source.GetValue(recorder) as MicWrapper : null;
            if (mic != null)
            {
                var clip = GameClip.GetValue(mic) as AudioClip; device = GameDevice.GetValue(mic) as string;
                if (Works(clip, device)) { From = "game voice chat"; return clip; }
            }
            if (lone != null)
            {
                var clip = LoneClip.GetValue(lone) as AudioClip; device = LoneDevice.GetValue(lone) as string;
                if (Works(clip, device)) { From = "game mic"; return clip; }
            }
            device = sharedDevice;
            if (Works(shared, sharedDevice)) { From = "open mic"; return shared; }
            device = ownDevice;
            if (own != null && Works(own, ownDevice)) { From = "own mic"; return own; }
            return null;
        }

        void Open()
        {
            var all = Microphone.devices;
            if (all.Length == 0) { From = "no mic found"; return; }
            string device = all[0];
            if (Preferred != null && Preferred.IsStatic) device = Preferred.Invoke(null, new object[] { device }) as string ?? device;
            string busy = Microphone.IsRecording(device) ? device : Array.Find(all, d => Microphone.IsRecording(d));
            if (busy != null)
            {
                shared = null; sharedDevice = busy;
                foreach (var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
                    if (clip != own && clip.name == "Microphone" && clip.length <= 60f && (shared == null || clip.GetInstanceID() < shared.GetInstanceID())) shared = clip;
                if (shared != null || busy == device) return;
            }
            if (own != null) UnityEngine.Object.Destroy(own);
            int low, high; Microphone.GetDeviceCaps(device, out low, out high);
            int rate = high == 0 ? 48000 : Mathf.Clamp(48000, low, high);
            ownDevice = device; own = Microphone.Start(device, true, 1, rate);
        }

        public delegate void Sink(float[] data, int frames, int channels, int rate, double endSeconds, float volume);
        public void Poll(Sink sink, double seconds)
        {
            float volume = Suite.MyVoice.V;
            if (volume <= 0f) return;
            string device; var clip = Find(out device);
            if (clip == null)
            {
                current = null;
                if (Time.unscaledTime < missing) return;
                missing = Time.unscaledTime + 3f;
                Open();
                return;
            }
            int position = Microphone.GetPosition(device), total = clip.samples, size = clip.frequency / 50 * clip.channels;
            if (clip != current) { current = clip; last = position; return; }
            if (block == null || block.Length != size) block = new float[size];
            int frames = size / clip.channels, ready = (position - last + total) % total;
            while (ready >= frames)
            {
                if (!clip.GetData(block, last)) return;
                last = (last + frames) % total; ready -= frames; Blocks++;
                for (int i = 0; i < size; i += clip.channels) Loudest = Mathf.Max(Loudest, Mathf.Abs(block[i]));
                sink(block, frames, clip.channels, clip.frequency, seconds - ready / (double)clip.frequency, volume);
            }
        }
    }
}
