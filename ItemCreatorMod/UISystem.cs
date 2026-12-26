using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;

namespace ItemCreatorMod
{
    public class UISystem : ModSystem
    {
        public static ModKeybind CreatorKeybind { get; private set; }
        private UserInterface creatorInterface;
        public ItemCreatorState CreatorState { get; private set; }
        public RecipeDropState RecipeState { get; private set; }
        public PackState PackState { get; private set; }
        public AttackState AttackState { get; private set; }
        public VfxState VfxState { get; private set; }
        public SwarmBladesState SwarmState { get; private set; }
        public ProjectileLookState LookState { get; private set; }
        public ArmorState ArmorState { get; private set; }
        public AccessoryState AccessoryState { get; private set; }
        public PublishState PublishState { get; private set; }

        public override void Load()
        {
            if (Main.dedServ) return;

            CreatorKeybind = KeybindLoader.RegisterKeybind(Mod, "Toggle Item Creator", "K");

            CreatorState = new ItemCreatorState();
            CreatorState.Activate();

            RecipeState = new RecipeDropState();
            RecipeState.Activate();

            PackState = new PackState();
            PackState.Activate();

            AttackState = new AttackState();
            AttackState.Activate();

            VfxState = new VfxState();
            VfxState.Activate();

            SwarmState = new SwarmBladesState();
            SwarmState.Activate();

            LookState = new ProjectileLookState();
            LookState.Activate();

            ArmorState = new ArmorState();
            ArmorState.Activate();

            AccessoryState = new AccessoryState();
            AccessoryState.Activate();

            PublishState = new PublishState();
            PublishState.Activate();

            creatorInterface = new UserInterface();
        }

        public override void Unload()
        {
            CreatorKeybind = null;
            CreatorState = null;
            RecipeState = null;
            PackState = null;
            AttackState = null;
            VfxState = null;
            SwarmState = null;
            LookState = null;
            Hints.Clear();
            ArmorState = null;
            AccessoryState = null;
            PublishState = null;
            creatorInterface = null;
        }

        public override void OnWorldLoad()
        {
            creatorInterface?.SetState(null);
            DataItem.RefreshMissingSprites();   // second chance for custom sprites that failed during startup
        }
        public override void OnWorldUnload() => creatorInterface?.SetState(null);

        public void Toggle()
        {
            if (creatorInterface == null || CreatorState == null) return;

            if (creatorInterface.CurrentState != null)
            {
                creatorInterface.SetState(null);
            }
            else
            {
                CreatorState.Refresh();
                creatorInterface.SetState(CreatorState);
            }
        }

        public void OpenRecipeState(int slot)
        {
            if (creatorInterface == null || RecipeState == null) return;
            RecipeState.Open(slot);
            creatorInterface.SetState(RecipeState);
        }

        public void OpenAttackState(int slot)
        {
            if (creatorInterface == null || AttackState == null) return;
            AttackState.Open(slot);
            creatorInterface.SetState(AttackState);
        }

        public void OpenVfxState(int slot)
        {
            if (creatorInterface == null || VfxState == null) return;
            VfxState.Open(slot);
            creatorInterface.SetState(VfxState);
        }

        public void OpenSwarmState(int slot)
        {
            if (creatorInterface == null || SwarmState == null) return;
            SwarmState.Open(slot);
            creatorInterface.SetState(SwarmState);
        }

        public void OpenAccessoryState(int slot)
        {
            if (creatorInterface == null || AccessoryState == null) return;
            AccessoryState.Open(slot);
            creatorInterface.SetState(AccessoryState);
        }

        public void OpenArmorState(int slot)
        {
            if (creatorInterface == null || ArmorState == null) return;
            ArmorState.Open(slot);
            creatorInterface.SetState(ArmorState);
        }

        public void OpenLookState(string itemName, ProjectileLook look, System.Func<ProjectileDef> preview)
        {
            if (creatorInterface == null || LookState == null) return;
            LookState.Open(itemName, look, preview);
            creatorInterface.SetState(LookState);
        }

        /// <summary>Back to the attack page without reloading it, so unsaved edits there are kept.</summary>
        public void ReturnToAttack()
        {
            if (creatorInterface == null || AttackState == null) return;
            creatorInterface.SetState(AttackState);
        }

        public void OpenPackState()
        {
            if (creatorInterface == null || PackState == null) return;
            PackState.Open();
            creatorInterface.SetState(PackState);
        }

        public void OpenPublishState(string pack)
        {
            if (creatorInterface == null || PublishState == null) return;
            PublishState.Open(pack);
            creatorInterface.SetState(PublishState);
        }

        public void ReturnToCreator()
        {
            if (creatorInterface == null || CreatorState == null) return;
            CreatorState.Refresh();   // the item list may have changed (packs toggled, items imported)
            creatorInterface.SetState(CreatorState);
        }

        public override void UpdateUI(GameTime gameTime)
        {
            Hints.BeginFrame();
            if (creatorInterface?.CurrentState != null)
                creatorInterface.Update(gameTime);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
            if (mouseTextIndex != -1)
            {
                layers.Insert(mouseTextIndex, new LegacyGameInterfaceLayer(
                    "ItemCreatorMod: ItemCreatorState",
                    delegate
                    {
                        if (creatorInterface?.CurrentState != null)
                        {
                            creatorInterface.Draw(Main.spriteBatch, Main.gameTimeCache);
                            Hints.Draw();
                        }
                        return true;
                    },
                    InterfaceScaleType.UI)
                );
            }
        }
    }

    public class ItemCreatorPlayer : ModPlayer
    {
        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (UISystem.CreatorKeybind != null && UISystem.CreatorKeybind.JustPressed)
                ModContent.GetInstance<UISystem>()?.Toggle();
        }
    }
}
