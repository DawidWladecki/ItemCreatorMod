using Terraria;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    public class ItemCreatorMod : Mod
    {
        public static ItemCreatorMod Instance { get; private set; }

        public override void Load()
        {
            Instance = this;
            ItemStore.Load();

            // Pre-register the pool of slot items. Their stats come from ItemStore at runtime.
            // (The keybind is registered in UISystem.Load.)
            for (int i = 0; i < ItemStore.MaxSlots; i++)
                AddContent(new DataItem(i));
        }

        public override void PostSetupContent()
        {
            // Packs carried by other mods (published presets). Before recipes are made, so their recipes work.
            ModPacks.InstallFromMods();

            if (Main.dedServ)
                return;

            // Load every item's sprite (custom PNGs included) on the main thread, where textures can be created.
            // Doing this during mod loading failed silently and left every item on the default sprite.
            Main.QueueMainThreadAction(() =>
            {
                for (int i = 0; i < ItemStore.MaxSlots; i++)
                    DataItem.RefreshSprite(i);
            });
        }

        public override void Unload()
        {
            Instance = null;
        }
    }
}