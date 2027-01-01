using GorillaNetworking;
using UnityEngine;

namespace Fozzy
{
    // What you are wearing. The game restores your outfit a while after it starts; changing anything before that would blank the saved one.
    internal static class Worn
    {
        static bool ready; static float since = -1;
        public static bool Ready
        {
            get
            {
                if (ready) return true; if (!CosmeticsController.hasInstance) return false; var c = CosmeticsController.instance;
                if (c.allCosmetics == null || c.allCosmetics.Count < 2 || !c.allCosmeticsDict_isInitialized || c.unlockedCosmetics == null || c.unlockedCosmetics.Count == 0) return false;
                foreach (var i in c.currentWornSet.items) if (!i.isNullItem && string.IsNullOrEmpty(i.itemName)) return false;
                if (since < 0) since = Time.unscaledTime; return ready = CosmeticsController.CanScrollOutfits() || Time.unscaledTime - since > 45;
            }
        }
        // The game looks an item up by its display name when it takes it off.
        public static bool Off(CosmeticsController.CosmeticItem i) { if (!Ready || i.isNullItem || string.IsNullOrEmpty(i.displayName)) return false; var c = CosmeticsController.instance; c.RemoveCosmeticItemFromSet(c.currentWornSet, i.displayName, true); return true; }
        public static void Finish() { CosmeticsController.instance.UpdateWornCosmetics(true); }
    }
}