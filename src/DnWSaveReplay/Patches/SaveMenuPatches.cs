using DnWSaveReplay.UI;
using HarmonyLib;

namespace DnWSaveReplay.Patches
{
    [HarmonyPatch(typeof(MenuSlotsLoad))]
    internal static class SaveMenuPatches
    {
        // The game fills in slots 1-3 first; the pager then draws the visible page over it.
        [HarmonyPostfix]
        [HarmonyPatch("OnShow")]
        private static void AfterShow(MenuSlotsLoad __instance) => SaveSlotPager.For(__instance).Show();

        // Buttons keep their original names (LoadSlot1-3), which mean "position on screen".
        [HarmonyPrefix]
        [HarmonyPatch(nameof(MenuSlotsLoad.OnEvent))]
        private static bool BeforeEvent(MenuSlotsLoad __instance, MenuEvent e, ref MenuResponse __result)
        {
            if (!(e is MenuEventUserIntent intent))
                return true;

            // While the editor is open it owns the screen; nothing may reach the menu behind it.
            if (ProgressEditor.Active)
            {
                if (intent.name == "Cancel")
                    ProgressEditor.Active.Cancel();
                __result = new MenuResponseHandled();
                return false;
            }

            MenuResponse response = SaveSlotPager.For(__instance).HandleSlotIntent(intent.name);
            if (response == null)
                return true;

            __result = response;
            return false;
        }
    }
}
