using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.Utilities.FileBrowser;

namespace ItemCreatorMod
{
    public class ItemCreatorState : UIState
    {
        const int RowsPerPage = 8;

        UIPanel root;
        SuggestionList suggest;
        int spriteItemId = ItemID.IronBroadsword;
        string spriteItemText = "";
        string lastSuggestText = "";
        UIInput nameBox, tipBox, dmgBox, useBox, kbBox, critBox, spriteBox, customSpriteBox, scaleBox;
        UIInput defenseBox, setNameBox;
        RaritySlider raritySlider;

        // Value as coins: platinum, gold, silver, copper (100 of each make one of the next).
        UIInput platBox, goldBox, silverBox, copperBox;
        UIText materialNote, armorNote, accessoryNote;

        // Every field's label, so a field and its label can be shown or hidden together.
        readonly Dictionary<UIInput, UIText> fieldLabels = new Dictionary<UIInput, UIText>();
        UITextPanel<string> kindBtn, autoBtn, saveBtn, packBtn;
        UIText status, pageText;
        UIElement listHost;
        UIInput listSearch;
        string lastListSearch = "";
        SpritePainter painter;

        string kind = "Sword";
        bool autoReuse = true;
        int editing = -1;
        int page;
        bool built;

        public override void OnInitialize() => Build();

        public void Refresh()
        {
            Build();
            ClosePainter();
            if (PackStore.Find(PackStore.Viewing) == null)
                PackStore.Viewing = PackStore.DefaultPack;
            UpdatePackButton();
            RefreshList();
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            if (built && suggest != null)
                UpdateSuggestions();

            // Filter the item list as you type (back to page 1 whenever the search changes).
            if (built && listSearch != null && listSearch.Text.Trim() != lastListSearch)
            {
                lastListSearch = listSearch.Text.Trim();
                page = 0;
                RefreshList();
            }
        }

        // ---------- sprite name dropdown ----------

        static string ItemName(int id) => Terraria.Lang.GetItemNameValue(id);

        /// <summary>An item ID from typed text: a number, or an exact item name. -1 if neither.</summary>
        static int FindItemId(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return -1;
            if (int.TryParse(text, out int id))
                return id >= 1 && id < ItemID.Count ? id : -1;

            foreach (int candidate in ItemCatalog.Search(text))
            {
                if (string.Equals(ItemName(candidate), text, StringComparison.OrdinalIgnoreCase))
                    return candidate;
                break;   // results are best-first; only the top one can be an exact match
            }
            return -1;
        }

        void SetSpriteItem(int id)
        {
            spriteItemId = Math.Clamp(id, 1, ItemID.Count - 1);
            spriteItemText = ItemName(spriteItemId);
            spriteBox.Text = spriteItemText;
            lastSuggestText = spriteItemText;
        }

        void PickSpriteItem(BossEntry entry)
        {
            SetSpriteItem(entry.Type);
            HideSuggestions();
        }

        void HideSuggestions()
        {
            if (suggest != null && suggest.Entries.Count > 0)
                suggest.SetEntriesBelow(new List<BossEntry>(), 230, 370);
        }

        void UpdateSuggestions()
        {
            string text = spriteBox.Text.Trim();
            bool show = text.Length > 0 && (spriteBox.Focused || suggest.IsMouseHovering) && text != spriteItemText;
            if (!show)
            {
                HideSuggestions();
                if (!spriteBox.Focused && text != spriteItemText)
                {
                    int exact = FindItemId(text);
                    SetSpriteItem(exact > 0 ? exact : spriteItemId);
                }
                lastSuggestText = "";
                return;
            }

            if (text != lastSuggestText)
            {
                lastSuggestText = text;
                var list = new List<BossEntry>();
                foreach (int id in ItemCatalog.Search(text))
                {
                    list.Add(new BossEntry { Type = id, Name = ItemName(id) });
                    if (list.Count >= 6) break;
                }
                suggest.SetEntriesBelow(list, 230, 370);
            }
        }

        // ---------- layout ----------

        void Build()
        {
            if (built) return;
            built = true;

            root = new UIPanel();
            root.Width.Set(780, 0);
            root.Height.Set(600, 0);
            root.HAlign = 0.5f;
            root.VAlign = 0.5f;
            root.SetPadding(0);
            root.BackgroundColor = new Color(25, 35, 75) * 0.95f;
            Append(root);

            AddText("Item Creator", 20, 14, 1.2f);
            AddText("Your items", 400, 16, 1f);
            UIHelpers.MakeButton(root, "X", 734, 10, 36, () => ModContent.GetInstance<UISystem>().Toggle());
            packBtn = UIHelpers.MakeButton(root, "Pack: Default", 505, 10, 220, CycleViewPack);

            // Left column: one row every 36px, labels at x=20, boxes at x=130.
            nameBox = AddField("Name", 52, "Item name", false, false, 30);
            tipBox = AddField("Tooltip", 88, "Description (optional)", false, false, 80);
            dmgBox = AddField("Damage", 124, "20", true);
            useBox = AddField("Use time", 160, "25 (lower = faster)", true);
            kbBox = AddField("Knockback", 196, "4", true, true);
            critBox = AddField("Crit %", 232, "4", true);
            UIText rarityLabel = AddText("Rarity", 20, 268 + 6, 0.85f);
            raritySlider = new RaritySlider(230);
            raritySlider.Left.Set(130, 0);
            raritySlider.Top.Set(268, 0);
            root.Append(raritySlider);
            Hints.RegisterLabel(raritySlider, rarityLabel);
            BuildValueRow(304);
            spriteBox = AddField("Sprite", 340, "Type an item name...", false, false, 40, 230);

            customSpriteBox = AddField("Custom PNG", 376, "No custom sprite", false, false, 260);
            Hints.Attach(UIHelpers.MakeButton(root, "Browse...", 130, 412, 110, BrowseForSprite),
                "Pick a picture (PNG or JPG) from your computer to use as this item's sprite.");
            Hints.Attach(UIHelpers.MakeButton(root, "Paint sprite", 250, 412, 110, OpenPainter),
                "Draw the item's sprite pixel by pixel, or load the chosen sprite and paint over it.");

            scaleBox = AddField("Scale", 448, "1.0", true, true, 4, 100);

            // Armour fields sit where the sword stats are; only one group shows at a time (see ApplyKindLayout).
            defenseBox = AddField("Defense", 124, "5", true, false, 3);
            setNameBox = AddField("Set name", 160, "e.g. Frost (empty = no set)", false, false, 40);
            armorNote = AddText("Pieces with the same set name form a set.", 130, 200, 0.75f);
            materialNote = AddText("Materials stack to 999 and are used in recipes.", 130, 130, 0.8f);
            accessoryNote = AddText("Choose what it does with its Effects button.", 130, 166, 0.75f);

            kindBtn = UIHelpers.MakeButton(root, "Type: Sword", 20, 486, 150, () => CycleKind(1));
            kindBtn.OnRightClick += (_, _) => CycleKind(-1);
            autoBtn = UIHelpers.MakeButton(root, "Auto-swing: On", 180, 486, 180, () =>
            {
                autoReuse = !autoReuse;
                UIHelpers.SetButtonText(autoBtn, "Auto-swing: " + (autoReuse ? "On" : "Off"), 180);
            });

            saveBtn = UIHelpers.MakeButton(root, "Create Item", 20, 524, 190, OnSave);
            Hints.Attach(UIHelpers.MakeButton(root, "Clear form", 220, 524, 140, ClearForm),
                "Empties the form so you can start a new item. Nothing is deleted.");

            status = AddText("Fill in the form and press Create.", 20, 566, 0.8f);

            // Right column: item list, paging, sprite preview.
            listHost = new UIElement();
            listHost.Left.Set(400, 0);
            listHost.Top.Set(55, 0);
            listHost.Width.Set(370, 0);
            listHost.Height.Set(300, 0);
            root.Append(listHost);

            UIHelpers.MakeButton(root, "<", 400, 355, 40, () => { page--; RefreshList(); });
            UIHelpers.MakeButton(root, ">", 450, 355, 40, () => { page++; RefreshList(); });
            pageText = AddText("", 500, 362, 0.8f);

            listSearch = new UIInput("Search your items...", false, false, 30);
            listSearch.Left.Set(520, 0);
            listSearch.Top.Set(388, 0);
            listSearch.Width.Set(250, 0);
            listSearch.Height.Set(30, 0);
            root.Append(listSearch);
            Hints.Attach(listSearch, "Find an item without flipping through pages. Type part of its name, its type (e.g. \"sword\", \"accessory\", \"helmet\") or words from its tooltip.\nOnly items in the pack shown at the top are searched. Empty the box to see them all again.");

            AddText("Sprite preview", 400, 398, 0.8f);
            var preview = new SpritePreview(
                () => spriteItemId,
                () => customSpriteBox.Text);
            preview.Left.Set(400, 0);
            preview.Top.Set(422, 0);
            preview.Width.Set(100, 0);
            preview.Height.Set(100, 0);
            root.Append(preview);

            Hints.Attach(UIHelpers.MakeButton(root, "Manage packs...", 520, 424, 220, OpenPacks),
                "Packs are folders for your items. Turn whole packs on or off, make new ones, or share them as a file.");
            AddText("Items work instantly.", 520, 466, 0.75f);
            AddText("Recipe: crafting. Attack/FX: swords. Armour.", 520, 488, 0.75f);
            AddText("To move an item: Edit it, change", 520, 510, 0.75f);
            AddText("Pack at the top, Save Changes.", 520, 530, 0.75f);

            // Added last so the dropdown draws over the fields beneath it.
            suggest = new SuggestionList();
            suggest.Left.Set(130, 0);
            suggest.DrawIcon = (sb, e, c, size) => IconDraw.Item(sb, e.Type, c, size);
            suggest.OnPick = PickSpriteItem;
            root.Append(suggest);
            SetSpriteItem(ItemID.IronBroadsword);

            ClearForm();
            ApplyKindLayout();
            AddHints();
        }

        /// <summary>Hover help for every field and button on this page.</summary>
        void AddHints()
        {
            Hints.Attach(nameBox, "What the item is called. This is the name shown in your inventory and when you hover over it.");
            Hints.Attach(tipBox, "Extra text shown under the item's stats when you hover over it, e.g. a bit of lore. Optional.");
            Hints.Attach(dmgBox, "How much damage one hit does, before the enemy's defense.\nFor comparison: Copper Shortsword 5, Iron Broadsword 10, Night's Edge 42, Zenith 190.");
            Hints.Attach(useBox, "How long one swing takes, in frames (60 frames = 1 second). Lower is faster.\n15 = very fast, 25 = normal, 35+ = slow and heavy.");
            Hints.Attach(kbBox, "How far a hit pushes enemies back. 0 = not at all, 4 = average, 6 = strong, 9 or more = very strong.");
            Hints.Attach(critBox, "Extra chance for a critical hit, which does double damage. Every player already has 4%, so 4 here gives 8% in total.");
            Hints.Attach(raritySlider, "Only changes the colour of the item's name. It doesn't change damage or price.\nUse it to show where the item fits: 0-3 before Hardmode, 4-8 in Hardmode, 9-11 endgame. Click or drag.");
            Hints.Attach(spriteBox, "The vanilla item whose picture this item uses. Type a name and pick one from the list.\nIgnored when a Custom PNG is set.");
            Hints.Attach(customSpriteBox, "Your own picture for the item, made with Browse or Paint sprite. Leave empty to use the Sprite above.");
            Hints.Attach(scaleBox, "Makes the item bigger or smaller. 1.0 = normal, 2.0 = twice as big. For swords this also makes the swing reach further.");
            Hints.Attach(defenseBox, "How much this piece protects you. Each point of defense takes some damage off every hit you take.\nFor comparison: Iron Chainmail 3, Hallowed Plate Mail 15, Solar Flare Breastplate 29.");
            Hints.Attach(setNameBox, "Give a helmet, chestplate and leggings the same set name to make them a set. Wearing all three turns on the set bonus, which you choose with the Armour button.");
            Hints.Attach(kindBtn, "What you're making:\nSword - a weapon you swing (it can also shoot).\nMaterial - a crafting ingredient that stacks to 999.\nHelmet, Chestplate, Leggings - armour.\nAccessory - worn in an accessory slot, like boots, bottles and emblems.\nClick for the next type, right-click for the previous one.");
            Hints.Attach(autoBtn, "On: hold the mouse button to keep swinging. Off: click once for every swing.");
            Hints.Attach(saveBtn, "Saves the item. It works in game straight away, no reload needed.");
            Hints.Attach(packBtn, "Which pack you're looking at. New items are saved into this pack. Click to switch pack.");
        }

        /// <summary>Shows only the fields that matter for the type of item being made.</summary>
        void ApplyKindLayout()
        {
            if (!built || defenseBox == null) return;
            bool weapon = ItemKinds.IsWeapon(kind);
            bool armor = ItemKinds.IsArmor(kind);
            bool material = ItemKinds.IsMaterial(kind);
            bool accessory = ItemKinds.IsAccessory(kind);

            foreach (UIInput box in new[] { dmgBox, useBox, kbBox, critBox })
                ShowField(box, weapon);
            Show(autoBtn, weapon);

            ShowField(defenseBox, armor || accessory);
            ShowField(setNameBox, armor);
            Show(armorNote, armor);
            Show(materialNote, material);
            Show(accessoryNote, accessory);

            // Keep the sprite dropdown on top of anything that was just re-added.
            if (suggest != null && root.HasChild(suggest))
            {
                root.RemoveChild(suggest);
                root.Append(suggest);
            }
        }

        void ShowField(UIInput box, bool show)
        {
            Show(box, show);
            if (fieldLabels.TryGetValue(box, out UIText label))
                Show(label, show);
        }

        void Show(UIElement element, bool show)
        {
            if (element == null) return;
            bool shown = root.HasChild(element);
            if (show && !shown) root.Append(element);
            else if (!show && shown) root.RemoveChild(element);
        }

        UIText AddText(string text, float x, float y, float scale = 0.9f)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            root.Append(t);
            return t;
        }

        /// <summary>The Value row: one box per coin, each with the coin's icon, so nobody has to count in copper.</summary>
        void BuildValueRow(float y)
        {
            UIText label = AddText("Value", 20, y + 6, 0.85f);
            platBox = CoinBox(130, y, ItemID.PlatinumCoin, 3);
            goldBox = CoinBox(188, y, ItemID.GoldCoin, 2);
            silverBox = CoinBox(246, y, ItemID.SilverCoin, 2);
            copperBox = CoinBox(304, y, ItemID.CopperCoin, 2);

            string help = "What the item is worth, in coins: platinum, gold, silver and copper (100 of each make one of the next).\n"
                + "Shops sell it for this much, and buy it back from you for a fifth of it.\n"
                + "Leave a box empty for 0. Example: 0 / 1 / 50 / 0 = 1 gold 50 silver.";
            Hints.RegisterLabel(platBox, label);
            foreach (UIInput box in new[] { platBox, goldBox, silverBox, copperBox })
                Hints.Attach(box, help);
        }

        UIInput CoinBox(float x, float y, int coinItem, int digits)
        {
            var box = new UIInput("0", true, false, digits);
            box.Left.Set(x, 0);
            box.Top.Set(y, 0);
            box.Width.Set(36, 0);
            box.Height.Set(30, 0);
            root.Append(box);

            var icon = new ItemIconElement(coinItem, 18);
            icon.Left.Set(x + 37, 0);
            icon.Top.Set(y + 6, 0);
            icon.Width.Set(18, 0);
            icon.Height.Set(18, 0);
            root.Append(icon);
            return box;
        }

        /// <summary>The value in copper coins, the unit the game uses.</summary>
        int ReadValue()
        {
            long total = (long)CoinCount(platBox, 999) * 1_000_000 + CoinCount(goldBox, 99) * 10_000
                + CoinCount(silverBox, 99) * 100 + CoinCount(copperBox, 99);
            return (int)Math.Clamp(total, 0, 100_000_000);
        }

        static int CoinCount(UIInput box, int max) => int.TryParse(box.Text, out int v) ? Math.Clamp(v, 0, max) : 0;

        void ShowValue(int copper)
        {
            copper = Math.Max(0, copper);
            platBox.Text = Coin(copper / 1_000_000);
            goldBox.Text = Coin(copper / 10_000 % 100);
            silverBox.Text = Coin(copper / 100 % 100);
            copperBox.Text = Coin(copper % 100);
        }

        static string Coin(int n) => n > 0 ? n.ToString() : "";

        UIInput AddField(string label, float y, string placeholder, bool numeric = false, bool dec = false, int max = 40, float width = 230)
        {
            UIText labelText = AddText(label, 20, y + 6, 0.85f);
            var box = new UIInput(placeholder, numeric, dec, max);
            fieldLabels[box] = labelText;
            Hints.RegisterLabel(box, labelText);
            box.Left.Set(130, 0);
            box.Top.Set(y, 0);
            box.Width.Set(width, 0);
            box.Height.Set(30, 0);
            root.Append(box);
            return box;
        }

        /// <summary>Sword, Material, Helmet, Chestplate, Leggings.</summary>
        void CycleKind(int delta)
        {
            string[] kinds = ItemKinds.All;
            int i = Array.IndexOf(kinds, ItemKinds.Normalise(kind));
            string old = kind;
            kind = kinds[(i + delta + kinds.Length) % kinds.Length];
            UIHelpers.SetButtonText(kindBtn, "Type: " + kind, 150);

            // Still showing the default sprite of the old kind? Swap to a fitting one.
            bool defaultSprite = spriteItemId == ItemID.IronBroadsword || spriteItemId == ItemID.HermesBoots
                || (ItemKinds.IsArmor(old) && spriteItemId == ItemKinds.DefaultLook(old));
            if (defaultSprite)
                SetSpriteItem(ItemKinds.IsArmor(kind) ? ItemKinds.DefaultLook(kind)
                    : ItemKinds.IsAccessory(kind) ? ItemID.HermesBoots : ItemID.IronBroadsword);

            ApplyKindLayout();
            if (ItemKinds.IsArmor(kind))
                SetStatus("Armour: set its worn look and stat bonuses with the Armour button once it's created.");
            else if (ItemKinds.IsMaterial(kind))
                SetStatus("Materials have no combat stats.");
            else if (ItemKinds.IsAccessory(kind))
                SetStatus("Accessory: choose its effects (double jump, dash, stats...) with the Effects button once it's created.");
            else
                SetStatus("Swords: set projectiles with Attack and effects with FX once it's created.");
        }

        // ---------- sprites ----------

        void BrowseForSprite()
        {
            if (Main.dedServ) return;

            var dialog = new NativeFileDialog();
            var filters = new[] { new ExtensionFilter("Image Files", "png", "jpg", "jpeg") };
            string selectedPath = dialog.OpenFilePanel("Select an Item Sprite", filters);

            if (!string.IsNullOrEmpty(selectedPath))
                customSpriteBox.Text = selectedPath;
        }

        void OpenPainter()
        {
            if (painter == null)
            {
                painter = new SpritePainter(path =>
                {
                    customSpriteBox.Text = path;
                    scaleBox.Text = "1.0"; // painted at the standard size, so no scaling
                    SetStatus("Sprite saved. Press Create / Save Changes to use it.");
                }, ClosePainter);
            }

            // "Start from: Sprite" loads the item sprite picked in the Sprite box.
            painter.ChosenSprite = () =>
            {
                Microsoft.Xna.Framework.Graphics.Texture2D t = SwarmSwords.ItemTexture(spriteItemId, out Rectangle f, out _);
                return (t, f);
            };
            painter.Open(kind, customSpriteBox.Text);
            if (!HasChild(painter))
                Append(painter);
        }

        void ClosePainter()
        {
            if (painter != null && HasChild(painter))
                RemoveChild(painter);
        }

        // ---------- form logic ----------

        void ClearForm()
        {
            editing = -1;
            nameBox.Text = "";
            tipBox.Text = "";
            dmgBox.Text = "20";
            useBox.Text = "25";
            kbBox.Text = "4";
            critBox.Text = "4";
            raritySlider.Value = 1;
            ShowValue(1000);   // 10 silver
            SetSpriteItem(ItemID.IronBroadsword);
            customSpriteBox.Text = "";
            scaleBox.Text = "1.0";
            kind = "Sword";
            autoReuse = true;
            defenseBox.Text = "5";
            setNameBox.Text = "";
            UIHelpers.SetButtonText(kindBtn, "Type: Sword", 150);
            UIHelpers.SetButtonText(autoBtn, "Auto-swing: On", 180);
            UIHelpers.SetButtonText(saveBtn, "Create Item", 190);
            ApplyKindLayout();
            SetStatus("Fill in the form and press Create.");
        }

        void LoadIntoForm(int slot)
        {
            var d = ItemStore.Slots[slot];
            if (d == null) return;

            editing = slot;
            nameBox.Text = d.Name;
            tipBox.Text = d.Tooltip ?? "";
            dmgBox.Text = d.Damage.ToString();
            useBox.Text = d.UseTime.ToString();
            kbBox.Text = d.Knockback.ToString(CultureInfo.InvariantCulture);
            critBox.Text = d.CritChance.ToString();
            raritySlider.Value = Math.Clamp(d.Rarity, 0, 11);
            ShowValue(d.Value);
            SetSpriteItem(d.TextureItemId);
            customSpriteBox.Text = d.CustomSpritePath ?? "";
            scaleBox.Text = d.Scale.ToString(CultureInfo.InvariantCulture);
            kind = ItemKinds.Normalise(d.Kind);
            autoReuse = d.AutoReuse;
            defenseBox.Text = (d.Armor?.Defense ?? 5).ToString();
            setNameBox.Text = d.Armor?.SetName ?? "";
            ApplyKindLayout();
            UIHelpers.SetButtonText(kindBtn, "Type: " + kind, 150);
            UIHelpers.SetButtonText(autoBtn, "Auto-swing: " + (autoReuse ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(saveBtn, "Save Changes", 190);
            SetStatus($"Editing \"{d.Name}\".");
        }

        void OpenVfxUI(int slot)
        {
            if (ItemStore.Slots[slot] == null) return;
            ModContent.GetInstance<UISystem>().OpenVfxState(slot);
        }

        void OpenAttackUI(int slot)
        {
            if (ItemStore.Slots[slot] == null) return;
            ModContent.GetInstance<UISystem>().OpenAttackState(slot);
        }

        void OpenRecipeUI(int slot)
        {
            if (ItemStore.Slots[slot] == null) return;
            ModContent.GetInstance<UISystem>().OpenRecipeState(slot);
        }

        void OpenArmorUI(int slot)
        {
            if (ItemStore.Slots[slot] == null) return;
            ModContent.GetInstance<UISystem>().OpenArmorState(slot);
        }

        void OnSave()
        {
            string name = nameBox.Text.Trim();
            if (name.Length == 0)
            {
                SetStatus("Give your item a name first.");
                return;
            }

            int typedSprite = FindItemId(spriteBox.Text);
            if (typedSprite > 0 && spriteBox.Text.Trim() != spriteItemText)
                SetSpriteItem(typedSprite);

            int slot = editing >= 0 ? editing : ItemStore.FirstFreeSlot();
            if (slot < 0)
            {
                SetStatus($"All {ItemStore.MaxSlots} slots are used. Delete an item first.");
                return;
            }

            // Keep the recipe and drops when editing an existing item.
            var existing = ItemStore.Slots[slot];

            ItemStore.Slots[slot] = new ItemDefinition
            {
                Name = name,
                Tooltip = tipBox.Text.Trim(),
                Kind = kind,
                Damage = ParseInt(dmgBox, 20, 0, 9999),
                UseTime = ParseInt(useBox, 25, 1, 200),
                Knockback = ParseFloat(kbBox, 4f, 0f, 100f),
                CritChance = ParseInt(critBox, 4, 0, 100),
                AutoReuse = autoReuse,
                Rarity = Math.Clamp(raritySlider.Value, 0, 11),
                Value = ReadValue(),
                TextureItemId = spriteItemId,
                CustomSpritePath = ItemStore.StoreSpriteCopy(customSpriteBox.Text.Trim()),
                Scale = ParseFloat(scaleBox, 1f, 0.01f, 10f),
                RecipeIngredients = existing?.RecipeIngredients ?? new List<RecipeIngredient>(),
                RecipeTileId = existing?.RecipeTileId ?? TileID.WorkBenches,
                NpcDrops = existing?.NpcDrops ?? new List<NpcDrop>(),
                ShopEntries = existing?.ShopEntries ?? new List<ShopEntry>(),
                Armor = existing?.Armor ?? new ArmorDef(),
                Pack = PackStore.Viewing,
                Reach = existing?.Reach ?? 1f,
                FaceMouse = existing?.FaceMouse ?? true,
                Projectile = existing?.Projectile ?? new ProjectileDef(),
                Vfx = existing?.Vfx ?? new VfxDef()
            };

            if (ItemKinds.IsAccessory(kind))
                ItemStore.Slots[slot].Armor.Defense = ParseInt(defenseBox, 0, 0, 999);

            if (ItemKinds.IsArmor(kind))
            {
                ArmorDef a = ItemStore.Slots[slot].Armor;
                a.Defense = ParseInt(defenseBox, a.Defense, 0, 999);
                string setName = setNameBox.Text.Trim();
                a.SetName = setName;

                // Joining a set that already has a bonus: take it on, so every piece of the set agrees.
                if (setName.Length > 0 && (a.SetBonuses == null || a.SetBonuses.Count == 0))
                {
                    foreach (int other in ArmorSets.Pieces(setName))
                    {
                        ArmorDef o = other != slot ? ItemStore.Slots[other]?.Armor : null;
                        if (o == null || o.SetBonuses == null || o.SetBonuses.Count == 0) continue;
                        a.SetBonuses = o.SetBonuses.Select(b => b.Clone()).ToList();
                        a.SetBonusText = o.SetBonusText;
                        a.SetShadows = o.SetShadows;
                        break;
                    }
                }
                if (a.LookItemId <= 0)
                    a.LookItemId = ItemKinds.DefaultLook(kind);
            }

            ItemStore.Save();
            DataItem.RefreshSprite(slot);
            LootSystem.SyncRecipe(slot);

            bool wasEditing = editing >= 0;
            ClearForm();
            RefreshList();
            string offNote = PackStore.IsActive(PackStore.Viewing) ? "" : " This pack is off, so the item is inactive.";
            SetStatus((wasEditing ? $"Saved \"{name}\"." : $"Created \"{name}\". Use Recipe on its row for crafting and drops.") + offNote);
        }

        void GiveItem(int slot)
        {
            int type = ItemStore.Types[slot];
            if (type <= 0) return;
            if (!PackStore.IsSlotActive(slot))
            {
                SetStatus("That item's pack is off. Turn it on under Manage packs first.");
                return;
            }
            Player p = Main.LocalPlayer;
            p.QuickSpawnItem(p.GetSource_Misc("ItemCreator"), type, 1);
        }

        void DeleteItem(int slot)
        {
            string name = ItemStore.Slots[slot]?.Name;
            ItemStore.Slots[slot] = null;
            ItemStore.Save();
            DataItem.RefreshSprite(slot);
            LootSystem.SyncRecipe(slot);
            if (editing == slot) ClearForm();
            RefreshList();
            SetStatus($"Deleted \"{name}\".");
        }

        // ---------- item list ----------

        void RefreshList()
        {
            listHost.RemoveAllChildren();

            var used = new List<int>();
            int total = 0;
            for (int i = 0; i < ItemStore.MaxSlots; i++)
            {
                ItemDefinition d = ItemStore.Slots[i];
                if (d == null) continue;
                total++;
                if (!PackStore.InPack(d, PackStore.Viewing))
                    continue;
                if (lastListSearch.Length > 0 && !SearchPicker.Matches(lastListSearch, d.Name + " " + d.Kind + " " + d.Tooltip + " " + d.Armor?.SetName))
                    continue;
                used.Add(i);
            }

            int pages = Math.Max(1, (used.Count + RowsPerPage - 1) / RowsPerPage);
            page = Math.Clamp(page, 0, pages - 1);
            pageText.SetText(lastListSearch.Length > 0
                ? $"Page {page + 1}/{pages} ({used.Count} found)"
                : $"Page {page + 1}/{pages} ({used.Count} here, {total}/{ItemStore.MaxSlots})");
            if (used.Count == 0 && lastListSearch.Length > 0)
            {
                var none = new UIText($"No items match \"{lastListSearch}\".", 0.85f);
                none.Top.Set(6, 0);
                listHost.Append(none);
            }

            for (int row = 0; row < RowsPerPage; row++)
            {
                int idx = page * RowsPerPage + row;
                if (idx >= used.Count) break;

                int slot = used[idx];
                string name = ItemStore.Slots[slot].Name;
                if (name.Length > 9) name = name.Substring(0, 8) + "..";

                float y = row * 36;
                var label = new UIText(name, 0.85f);
                if (!PackStore.IsActive(PackStore.Viewing))
                    label.TextColor = Color.Gray;
                label.Left.Set(0, 0);
                label.Top.Set(y + 6, 0);
                listHost.Append(label);

                int s = slot;
                string rowKind = ItemStore.Slots[slot].Kind;
                bool hasAttack = ItemKinds.IsWeapon(rowKind);
                UIHelpers.MakeButton(listHost, "Give", 96, y, 38, () => GiveItem(s));
                UIHelpers.MakeButton(listHost, "Edit", 138, y, 38, () => LoadIntoForm(s));
                UIHelpers.MakeButton(listHost, "Recipe", 180, y, 54, () => OpenRecipeUI(s));
                if (hasAttack)
                {
                    UIHelpers.MakeButton(listHost, "Attack", 238, y, 54, () => OpenAttackUI(s));
                    UIHelpers.MakeButton(listHost, "FX", 296, y, 30, () => OpenVfxUI(s));
                }
                else if (ItemKinds.IsArmor(rowKind))
                {
                    UIHelpers.MakeButton(listHost, "Armour", 238, y, 88, () => OpenArmorUI(s));
                }
                else if (ItemKinds.IsAccessory(rowKind))
                {
                    UIHelpers.MakeButton(listHost, "Effects", 238, y, 88, () => ModContent.GetInstance<UISystem>().OpenAccessoryState(s));
                }
                UIHelpers.MakeButton(listHost, "Del", 330, y, 34, () => DeleteItem(s));
            }
        }

        // ---------- packs ----------

        void CycleViewPack()
        {
            var packs = PackStore.Packs;
            int index = packs.FindIndex(p => string.Equals(p.Name, PackStore.Viewing, StringComparison.OrdinalIgnoreCase));
            PackStore.Viewing = packs[(index + 1) % packs.Count].Name;
            page = 0;
            UpdatePackButton();
            RefreshList();
            SetStatus(PackStore.IsActive(PackStore.Viewing)
                ? $"Showing pack \"{PackStore.Viewing}\". New items are saved into it."
                : $"Showing pack \"{PackStore.Viewing}\", which is off. Its items are not in the game.");
        }

        void UpdatePackButton()
        {
            string name = PackStore.Viewing;
            if (name.Length > 14) name = name.Substring(0, 13) + "..";
            string state = PackStore.IsActive(PackStore.Viewing) ? "" : " (off)";
            UIHelpers.SetButtonText(packBtn, "Pack: " + name + state, 220);
        }

        void OpenPacks() => ModContent.GetInstance<UISystem>().OpenPackState();

        void SetStatus(string text) => status?.SetText(text);

        // ---------- parsing ----------

        static int ParseInt(UIInput box, int fallback, int min, int max)
        {
            return int.TryParse(box.Text, out int v) ? Math.Clamp(v, min, max) : fallback;
        }

        static float ParseFloat(UIInput box, float fallback, float min, float max)
        {
            return float.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)
                ? Math.Clamp(v, min, max) : fallback;
        }
    }
}
