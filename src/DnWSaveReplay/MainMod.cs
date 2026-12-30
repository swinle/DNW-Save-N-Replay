using DnWModLoader;
using DnWModLoader.Config;
using DnWModLoader.Logging;
using DnWSaveReplay.Saves;
using DnWSaveReplay.UI;

namespace DnWSaveReplay
{
    public sealed class MainMod : Mod
    {
        private static ConfigEntry<int> _maxSlots;
        private static ConfigEntry<int> _backupsPerSlot;

        internal static ModLogger Log { get; private set; }

        internal static int MaxSlots => _maxSlots.Value;

        internal static int BackupsPerSlot => _backupsPerSlot.Value;

        // The loader applies this assembly's [HarmonyPatch] classes automatically (AutoPatch).
        public override void OnInitialize()
        {
            Log = Logger;
            _maxSlots = Config.BindRange("Slots", "MaxSlots", 30, 3, 999,
                "Number of save slots. Lowering it only hides slots; their files are kept.", 1);
            _backupsPerSlot = Config.BindRange("Backups", "BackupsPerSlot", 20, 1, 200,
                "How many recent backups to keep per slot. The newest of each progress value is also kept.", 1);
            SaveSlots.VerifyGameMethods();
        }

        public override void OnUpdate() => Notice.Tick();
    }
}
