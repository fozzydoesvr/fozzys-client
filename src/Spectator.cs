using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FozzysModChecker
{
    public sealed class Spectator
    {
        public enum View { Off, Behind, Eyes }
        const float Fps = 20f, Width = 0.32f, Height = 0.18f;

        readonly Transform menu;
        GameObject screen;
        Camera cam;
        RenderTexture picture;
        Tracked target;
        float nextFrame;

        public View Mode { get; private set; }
        public Spectator(Transform menuRoot) { menu = menuRoot; }
        public bool Watching(Tracked t) { return Mode != View.Off && target == t; }

        public void Cycle(Tracked t)
        {
            View next = !Watching(t) ? View.Behind : Mode == View.Behind ? View.Eyes : View.Off;
            if (next == View.Off || t.Rig == null) { Stop(); return; }
            if (cam == null) Create();
            target = t; Mode = next; nextFrame = 0;
            Aim(true);
            screen.SetActive(true);
        }

        public void Stop()
        {
            Mode = View.Off; target = null;
            if (cam != null) cam.enabled = false;
            if (screen != null) screen.SetActive(false);
        }

        void Create()
        {
            picture = new RenderTexture(512, 288, 24, RenderTextureFormat.RGB111110Float) { name = "FozzySpectate" };
            var go = new GameObject("FozzySpectateCamera");
            Object.DontDestroyOnLoad(go);
            cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.targetTexture = picture;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f; cam.depth = -50f;
            var extra = go.AddComponent<UniversalAdditionalCameraData>();
            extra.allowXRRendering = false; extra.renderPostProcessing = false; extra.renderShadows = false;

            screen = new GameObject("SpectateScreen");
            screen.transform.SetParent(menu, false);
            screen.transform.localPosition = new Vector3(0f, MenuView.H / 2 + 0.018f + Height / 2f, 0f);
            Ui.Themed(screen.transform, "Frame", Width + 0.014f, Height + 0.014f, 0.012f, 0.008f, Ui.Tone.Body);
            var q = Ui.Quad(screen.transform, "Picture", 1f, picture, 3);
            q.transform.localPosition = new Vector3(0, 0, -0.0015f);
            q.transform.localScale = new Vector3(Width, Height, 1f);
        }

        public void Tick(bool menuOpen)
        {
            if (Mode == View.Off) return;
            if (!menuOpen || !target.Present || target.Rig == null || !target.Rig.gameObject.activeInHierarchy) { Stop(); return; }
            Aim(false);
            bool draw = Time.unscaledTime >= nextFrame;
            if (draw) nextFrame = Time.unscaledTime + 1f / Fps;
            cam.enabled = draw;
        }

        void Aim(bool snap)
        {
            Transform head = target.Rig.headMesh.transform;
            float s = target.Rig.scaleFactor;
            cam.cullingMask = Camera.main.cullingMask;
            Vector3 pos; Quaternion rot;
            if (Mode == View.Eyes)
            {
                pos = head.position + head.forward * (0.22f * s);
                rot = head.rotation;
                cam.fieldOfView = 85f;
            }
            else
            {
                Vector3 back = -Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                pos = head.position + (back * 2f + Vector3.up * 0.7f) * s;
                RaycastHit wall;
                if (Physics.Linecast(head.position, pos, out wall, GorillaLocomotion.GTPlayer.Instance.locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
                    pos = Vector3.Lerp(head.position, wall.point, 0.85f);
                rot = Quaternion.LookRotation(head.position - pos + Vector3.up * 0.001f);
                cam.fieldOfView = 65f;
            }
            float k = snap || (cam.transform.position - pos).sqrMagnitude > 25f ? 1f : 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, k);
        }
    }
}