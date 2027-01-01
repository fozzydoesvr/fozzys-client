using System;
using System.Collections.Generic;
using System.Reflection;
using GorillaNetworking;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fozzy
{
    // A gorilla only you can see, built from your own rig: the wardrobe mannequin and the replay ghosts.
    internal sealed class Figure
    {
        // The bones that matter, parents first, so a pose is just one rotation per entry.
        internal sealed class Skeleton
        {
            public readonly List<Transform> Nodes = new List<Transform>(); public readonly List<int> Parent = new List<int>(); readonly Dictionary<Transform, int> index = new Dictionary<Transform, int>(); readonly VRRig rig;
            public Skeleton(VRRig r) { rig = r; Visit(r.transform); foreach (var b in r.mainSkin.bones) if (b != null) Visit(b); Visit(r.headMesh.transform); }
            int Visit(Transform t) { int i; if (index.TryGetValue(t, out i)) return i; int p = -1; if (t != rig.transform) { if (t.parent == null || !t.IsChildOf(rig.transform)) return -1; p = Visit(t.parent); } i = Nodes.Count; Nodes.Add(t); Parent.Add(p); index[t] = i; return i; }
            public int Find(Transform t) { int i; while (t != null) { if (index.TryGetValue(t, out i)) return i; t = t.parent; } return 0; }
            public int Exact(Transform t) { int i; return t != null && index.TryGetValue(t, out i) ? i : -1; }
            public bool Alive { get { return rig != null && Nodes.Count > 0 && Nodes[Nodes.Count - 1] != null; } }
        }
        sealed class Piece { public string Item; public CosmeticsController.CosmeticSlots Slot; public readonly List<GameObject> Made = new List<GameObject>(); public bool Done; public float Until; public Texture Look; }

        public readonly GameObject Root; public readonly Transform[] Nodes; public readonly Transform Head; readonly Skeleton from; readonly List<Piece> worn = new List<Piece>(); readonly List<Renderer> skins = new List<Renderer>(); readonly List<Material> mine = new List<Material>(); int material = -1; Color color;
        static readonly PropertyInfo known = AccessTools.Property(typeof(VRRig), "cosmetics");
        static Skeleton own; public static Skeleton Own { get { return own == null || !own.Alive ? own = new Skeleton(People.Me) : own; } }

        public Figure(string name)
        {
            from = Own; Root = new GameObject(name); UnityEngine.Object.DontDestroyOnLoad(Root); Nodes = new Transform[from.Nodes.Count]; Nodes[0] = Root.transform;
            for (int i = 1; i < Nodes.Length; i++) { var s = from.Nodes[i]; var t = new GameObject(s.name).transform; t.SetParent(Nodes[from.Parent[i]], false); t.localPosition = s.localPosition; t.localRotation = s.localRotation; t.localScale = s.localScale; Nodes[i] = t; }
            Head = Nodes[from.Exact(People.Me.headMesh.transform)]; var me = People.Me; var not = new HashSet<Transform>(); var l = known == null ? null : known.GetValue(me, null) as List<GameObject>; if (l != null) foreach (var g in l) if (g != null) not.Add(g.transform); foreach (var g in me.activeCosmetics) if (g != null) not.Add(g.transform);
            foreach (var r in me.GetComponentsInChildren<Renderer>(false)) if (r == me.mainSkin || Wanted(r) && !Under(r.transform, not, me.transform) && !Worn(r.transform, me.transform)) { var c = Copy(r, Nodes[from.Find(r.transform)], from.Nodes[from.Find(r.transform)]); if (c != null) skins.Add(c); }
        }
        static bool Under(Transform t, HashSet<Transform> set, Transform top) { while (t != null && t != top) { if (set.Contains(t)) return true; t = t.parent; } return false; }
        static bool Worn(Transform t, Transform top) { while (t != null && t != top) { string n = t.name; if (n.StartsWith("Fozzy") || n.Contains("Tablet") || n.IndexOf("holdable", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Slingshot", StringComparison.OrdinalIgnoreCase) >= 0) return true; t = t.parent; } return false; }
        static bool Wanted(Renderer r) { if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer) || !r.enabled || r.forceRenderingOff) return false; int n = r.gameObject.layer; if (n == 5 || n == 14 || n == 18 || r.GetComponent<TMP_Text>() != null || r.sharedMaterial == null) return false; return MeshOf(r) != null; }
        static Mesh MeshOf(Renderer r) { var s = r as SkinnedMeshRenderer; if (s != null) return s.sharedMesh; var f = r.GetComponent<MeshFilter>(); return f == null ? null : f.sharedMesh; }

        Renderer Copy(Renderer r, Transform to, Transform anchor)
        {
            var mesh = MeshOf(r); if (mesh == null || mesh.vertexCount == 0) return null; var go = new GameObject(r.name); var t = go.transform; t.SetParent(to, false); Renderer made; var skin = r as SkinnedMeshRenderer;
            t.localPosition = anchor.InverseTransformPoint(r.transform.position); t.localRotation = Quaternion.Inverse(anchor.rotation) * r.transform.rotation; Vector3 a = anchor.lossyScale, b = r.transform.lossyScale; t.localScale = new Vector3(b.x / Mathf.Max(1e-5f, a.x), b.y / Mathf.Max(1e-5f, a.y), b.z / Mathf.Max(1e-5f, a.z));
            if (skin != null)
            {
                var bones = new Transform[skin.bones.Length]; bool all = bones.Length > 0; for (int i = 0; i < bones.Length; i++) { int n = from.Exact(skin.bones[i]); if (n < 0) { all = false; n = from.Find(skin.bones[i]); } bones[i] = Nodes[Mathf.Max(0, n)]; }
                if (all) { var s = go.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = mesh; s.bones = bones; int rb = from.Exact(skin.rootBone); s.rootBone = rb >= 0 ? Nodes[rb] : to; s.localBounds = skin.localBounds; s.updateWhenOffscreen = true; made = s; }
                else { var baked = new Mesh(); skin.BakeMesh(baked, true); go.AddComponent<MeshFilter>().sharedMesh = baked; t.localScale = Vector3.one * (1f / Mathf.Max(1e-5f, a.x)); made = go.AddComponent<MeshRenderer>(); }
            }
            else { go.AddComponent<MeshFilter>().sharedMesh = mesh; made = go.AddComponent<MeshRenderer>(); }
            made.sharedMaterials = r.sharedMaterials; var look = new MaterialPropertyBlock(); r.GetPropertyBlock(look); made.SetPropertyBlock(look); made.shadowCastingMode = ShadowCastingMode.Off; made.gameObject.layer = Layer; return made;
        }
        public static int Layer = 0;

        public void Paint(Color c, int look)
        {
            if (color == c && material == look && mine.Count > 0) return; color = c; material = look; var me = People.Me; if (skins.Count == 0) return; Renderer body = skins.Find(x => x.name == me.mainSkin.name) ?? skins[0];
            foreach (var m in mine) UnityEngine.Object.Destroy(m); mine.Clear(); var all = me.materialsToChangeTo; var use = look > 0 && all != null && look < all.Length && all[look] != null ? all[look] : me.myDefaultSkinMaterialInstance != null ? me.myDefaultSkinMaterialInstance : me.mainSkin.sharedMaterial; var copy = new Material(use); if (look <= 0) copy.color = c; mine.Add(copy);
            var list = body.sharedMaterials; for (int i = 0; i < list.Length; i++) if (list[i] == me.mainSkin.sharedMaterial || i == 0) list[i] = copy; body.sharedMaterials = list;
        }

        // Shows an item on this figure alone. Nothing is equipped, sent to anyone or unlocked.
        public void Wear(string item, CosmeticsController.CosmeticSlots slot) { TakeOff(slot); if (string.IsNullOrEmpty(item)) return; worn.Add(new Piece { Item = item, Slot = slot, Until = Time.unscaledTime + 8f }); People.Me.cosmeticsObjectRegistry.Cosmetic(item); }
        public void TakeOff(CosmeticsController.CosmeticSlots slot) { for (int i = worn.Count - 1; i >= 0; i--) if (worn[i].Slot == slot) { foreach (var g in worn[i].Made) UnityEngine.Object.Destroy(g); worn.RemoveAt(i); } }
        public void Bare() { foreach (var w in worn) foreach (var g in w.Made) UnityEngine.Object.Destroy(g); worn.Clear(); }
        public bool Loading { get { return worn.Exists(w => !w.Done && Time.unscaledTime < w.Until); } }
        public bool Failed(string item) { var w = worn.Find(x => x.Item == item); return w != null && (w.Done && w.Made.Count == 0 || !w.Done && Time.unscaledTime >= w.Until); }
        public void Tick()
        {
            foreach (var w in worn)
            {
                if (w.Done || Time.unscaledTime > w.Until) continue; CosmeticItemInstance got; if (!People.Me.cosmeticsObjectRegistry.TryGetLoaded(w.Item, out got) || got == null) continue; w.Done = true; string s = w.Slot.ToString(); bool left = s.EndsWith("Left"), right = s.EndsWith("Right");
                Add(w, got.objects); if (left) Add(w, got.leftObjects); if (right) Add(w, got.rightObjects); if (w.Made.Count == 0) { Add(w, got.holdableObjects); if (w.Made.Count == 0) Add(w, got.rightObjects); }
            }
        }
        void Add(Piece w, IList<GameObject> l)
        {
            if (l == null) return; foreach (var g in l)
            {
                if (g == null) continue; foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                {
                    if (!Wanted(r)) continue; bool on = true; for (var t = r.transform; t != null && t != g.transform; t = t.parent) if (!t.gameObject.activeSelf) on = false; if (!on) continue;
                    int n = from.Find(r.transform); var c = Copy(r, Nodes[n], from.Nodes[n]); if (c != null) w.Made.Add(c.gameObject);
                }
            }
        }
        public void PoseLike(VRRig r) { var s = r == People.Me ? from : new Skeleton(r); for (int i = 1; i < Nodes.Length && i < s.Nodes.Count; i++) if (s.Nodes[i] != null) { Nodes[i].localPosition = s.Nodes[i].localPosition; Nodes[i].localRotation = s.Nodes[i].localRotation; } }
        public void Destroy() { Bare(); foreach (var m in mine) UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(Root); }
        public int Pieces { get { int n = skins.Count; foreach (var w in worn) n += w.Made.Count; return n; } }
    }
}
