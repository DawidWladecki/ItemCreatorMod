using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>
    /// Crafting + boss-drop editor for one created item.
    /// Crafting tab: search every vanilla item, pick one, set a quantity, add it.
    /// Boss Drops tab: click a boss, set the drop chance, add it.
    /// Every change is saved straight away and applies without reloading.
    /// </summary>
    public class RecipeDropState : UIState
    {
        const int MaxIngredients = 10;
        const int MaxDrops = 10;

        // Crafting stations offered in the picker (tile IDs). -1 = craft by hand.
        static readonly (string Name, int Tile)[] Stations =
        {
            ("By hand", -1),
            ("Work Bench", 18),
            ("Furnace", 17),
            ("Iron / Lead Anvil", 16),
            ("Mythril / Orichalcum Anvil", 134),
            ("Hellforge", 77),
            ("Adamantite / Titanium Forge", 133),
            ("Tinkerer's Workshop", 114),
            ("Alchemy Table", 355),
            ("Placed Bottle", 13),
            ("Loom", 86),
            ("Sawmill", 106),
            ("Heavy Work Bench", 304),
            ("Demon / Crimson Altar", 26),
            ("Cooking Pot", 96),
            ("Ancient Manipulator", 412),
        };

        UIPanel root;
        UITextPanel<string> tabRecipeBtn, tabDropBtn, stationBtn;
        UIElement recipePanel, dropPanel;
        UIText subtitle, status;

        // Crafting tab
        UIInput searchBox, qtyBox;
        ItemPickerGrid grid;
        UIText pageText, selectedName;
        ItemIconElement selectedIcon;
        UIElement ingredientList;
        int selectedItem;
        string lastQuery = null;

        // Boss tab
        BossGrid bossGrid;
        UIInput chanceBox, otherNpcBox;
        SuggestionList suggest;
        BossEntry otherChoice;
        string otherChoiceText = "";
        string lastSuggestText = "";
        UIText selectedBossText, bossPageText;
        UITextPanel<string> sourceBtn;
        UIElement dropList;
        BossEntry selectedBoss;
        List<string> sources = new List<string> { "All" };
        int sourceIndex;

        int editingSlot = -1;
        int tab;                                   // 0 crafting, 1 boss drops, 2 shops
        bool isRecipeTab => tab == 0;
        bool built;

        // Shops tab
        const int MaxShops = 10;
        UIElement shopPanel, shopList;
        UITextPanel<string> tabShopBtn, whenBtn;
        BossGrid shopGrid;
        UIText selectedShopText, shopPageText;
        UIInput goldBox, silverBox, otherShopBox;
        SuggestionList shopSuggest;
        BossEntry selectedShop, otherShopChoice;
        string otherShopChoiceText = "", lastShopSuggestText = "";
        int shopCondition;

        public override void OnInitialize() => Build();

        ItemDefinition Def => editingSlot >= 0 && editingSlot < ItemStore.MaxSlots ? ItemStore.Slots[editingSlot] : null;

        public void Open(int slot)
        {
            editingSlot = slot;
            Build();

            selectedItem = 0;
            selectedIcon.Id = 0;
            selectedName.SetText("Click an item below");
            searchBox.Text = "";
            qtyBox.Text = "1";
            chanceBox.Text = "25";
            otherNpcBox.Text = "";
            otherChoice = null;
            otherChoiceText = "";
            lastSuggestText = "";
            HideSuggestions();
            BossCatalog.Invalidate();
            NpcCatalog.Invalidate();   // picks up bosses from mods enabled since last time
            selectedBoss = null;
            sourceIndex = 0;
            ApplyBossFilter();
            selectedBossText.SetText("Click a boss above (or Any Boss).");

            lastQuery = "";
            grid.SetItems(ItemCatalog.Search(""));
            UpdatePageText();

            tab = 0;
            selectedShop = null;
            otherShopChoice = null;
            otherShopChoiceText = "";
            otherShopBox.Text = "";
            goldBox.Text = "";
            silverBox.Text = "";
            shopCondition = 0;
            shopGrid.SetEntries(TownCatalog.All());
            selectedShopText.SetText("Click a shopkeeper above.");
            UpdateShopPageText();
            UpdateWhenText();
            SwitchTab();
            RefreshAll();
            SetStatus("Changes save automatically and work right away.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            // Re-filter the item grid whenever the search text changes.
            if (built && isRecipeTab && searchBox.Text != lastQuery)
            {
                lastQuery = searchBox.Text;
                grid.SetItems(ItemCatalog.Search(lastQuery));
                UpdatePageText();
            }

            if (built && tab == 1)
                UpdateSuggestions();
            if (built && tab == 2)
                UpdateShopSuggestions();
        }

        // ---------- mob autocomplete ----------

        void HideSuggestions()
        {
            if (suggest != null && suggest.Entries.Count > 0)
                suggest.SetEntries(new List<BossEntry>(), 190, 414);
        }

        void UpdateSuggestions()
        {
            string text = otherNpcBox.Text.Trim();
            bool show = text.Length > 0 && (otherNpcBox.Focused || suggest.IsMouseHovering)
                && !(otherChoice != null && text == otherChoiceText);

            if (!show)
            {
                HideSuggestions();
                lastSuggestText = "";
                return;
            }

            if (text != lastSuggestText)
            {
                lastSuggestText = text;
                otherChoice = null;   // typing again cancels an earlier pick
                List<BossEntry> found = NpcCatalog.Search(text, 6);
                suggest.SetEntries(found, 190, 414);
            }
        }

        void PickSuggestion(BossEntry entry)
        {
            otherChoice = entry;
            otherChoiceText = entry.Name;
            otherNpcBox.Text = entry.Name;
            lastSuggestText = "";
            HideSuggestions();
            SetStatus($"Picked {entry.Name}. Set the chance, then press Add.");
        }

        // ---------- layout ----------

        void Build()
        {
            if (built) return;
            built = true;

            root = new UIPanel();
            root.Width.Set(820, 0);
            root.Height.Set(580, 0);
            root.HAlign = 0.5f;
            root.VAlign = 0.5f;
            root.SetPadding(0);
            root.BackgroundColor = new Color(25, 35, 75) * 0.95f;
            Append(root);

            AddText(root, "Recipe, Drops & Shops", 20, 14, 1.2f);
            subtitle = AddText(root, "", 20, 48, 0.85f);

            tabRecipeBtn = UIHelpers.MakeButton(root, "Crafting", 300, 10, 130, () => { tab = 0; SwitchTab(); });
            tabDropBtn = UIHelpers.MakeButton(root, "Drops", 436, 10, 130, () => { tab = 1; SwitchTab(); });
            tabShopBtn = UIHelpers.MakeButton(root, "Shops", 572, 10, 130, () => { tab = 2; SwitchTab(); });
            UIHelpers.MakeButton(root, "Done", 710, 10, 90, () => Terraria.ModLoader.ModContent.GetInstance<UISystem>().ReturnToCreator());

            status = AddText(root, "", 20, 552, 0.8f);

            BuildRecipeTab();
            BuildDropTab();
            BuildShopTab();

            Hints.Attach(tabRecipeBtn, "How the item is crafted: what goes into it and where.");
            Hints.Attach(tabDropBtn, "Which enemies or bosses drop the item when killed, and how often.");
            Hints.Attach(tabShopBtn, "Which town NPCs sell the item, for how much, and when.");
            Hints.Attach(searchBox, "Type part of an item's name to find ingredients, e.g. \"bar\" or \"gel\".");
            Hints.Attach(qtyBox, "How many of the selected item the recipe needs.");
            Hints.Attach(stationBtn, "What you have to stand next to when crafting it, e.g. a Work Bench or an Anvil. Click to change.");
            Hints.Attach(chanceBox, "The chance of a drop each time that enemy is killed. 100 = always, 25 = one kill in four on average, 1 = rare.");
            Hints.Attach(otherNpcBox, "Any enemy, not just bosses. Type a name like \"Zombie\" or \"Slime\" and pick from the list.");
            Hints.Attach(goldBox, "The price in gold coins. Leave gold and silver at 0 to use the item's own Value.");
            Hints.Attach(silverBox, "The price in silver coins (100 silver = 1 gold).");
            Hints.Attach(whenBtn, "When the NPC has it in stock, e.g. only at night or only after a boss is beaten. Click for the next option, right-click for the previous.");
            Hints.Attach(otherShopBox, "Any NPC with a shop, including ones from other mods. Type a name and pick from the list.");
        }

        void BuildRecipeTab()
        {
            recipePanel = new UIElement();
            recipePanel.Width.Set(820, 0);
            recipePanel.Height.Set(480, 0);
            recipePanel.Top.Set(80, 0);

            AddSubPanel(recipePanel, 490, 0, 310, 470);

            // --- left: item picker ---
            AddText(recipePanel, "Search", 20, 6, 0.85f);
            searchBox = new UIInput("Type an item name...", false, false, 30);
            searchBox.Left.Set(90, 0);
            searchBox.Width.Set(346, 0);
            searchBox.Height.Set(30, 0);
            recipePanel.Append(searchBox);

            grid = new ItemPickerGrid();
            grid.Left.Set(20, 0);
            grid.Top.Set(42, 0);
            grid.OnSelect = id =>
            {
                selectedItem = id;
                selectedIcon.Id = id;
                selectedName.SetText(Terraria.Lang.GetItemNameValue(id));
            };
            recipePanel.Append(grid);

            UIHelpers.MakeButton(recipePanel, "<", 20, 312, 40, () => { grid.ChangePage(-1); UpdatePageText(); });
            UIHelpers.MakeButton(recipePanel, ">", 66, 312, 40, () => { grid.ChangePage(1); UpdatePageText(); });
            pageText = AddText(recipePanel, "", 116, 318, 0.8f);

            AddText(recipePanel, "Selected:", 20, 362, 0.85f);
            selectedIcon = new ItemIconElement(0, 36);
            selectedIcon.Left.Set(100, 0);
            selectedIcon.Top.Set(354, 0);
            recipePanel.Append(selectedIcon);
            selectedName = AddText(recipePanel, "Click an item below", 146, 362, 0.85f);

            AddText(recipePanel, "Quantity", 20, 406, 0.85f);
            UIHelpers.MakeButton(recipePanel, "-", 100, 400, 32, () => AdjustQty(-1));
            qtyBox = new UIInput("1", true, false, 4);
            qtyBox.Left.Set(138, 0);
            qtyBox.Top.Set(400, 0);
            qtyBox.Width.Set(64, 0);
            qtyBox.Height.Set(30, 0);
            recipePanel.Append(qtyBox);
            UIHelpers.MakeButton(recipePanel, "+", 208, 400, 32, () => AdjustQty(1));
            UIHelpers.MakeButton(recipePanel, "Add to recipe", 250, 400, 186, AddIngredient);

            AddText(recipePanel, "Click an item, set how many, then press Add.", 20, 442, 0.75f);

            // --- right: current recipe ---
            AddText(recipePanel, "Ingredients", 500, 6, 1f);

            ingredientList = new UIElement();
            ingredientList.Left.Set(500, 0);
            ingredientList.Top.Set(42, 0);
            ingredientList.Width.Set(290, 0);
            ingredientList.Height.Set(340, 0);
            recipePanel.Append(ingredientList);

            AddText(recipePanel, "Crafting station (click to change)", 500, 392, 0.8f);
            stationBtn = UIHelpers.MakeButton(recipePanel, "Station", 500, 418, 290, CycleStation);
        }

        void BuildDropTab()
        {
            dropPanel = new UIElement();
            dropPanel.Width.Set(820, 0);
            dropPanel.Height.Set(480, 0);
            dropPanel.Top.Set(80, 0);

            AddSubPanel(dropPanel, 490, 0, 310, 470);

            // --- left: boss tiles (vanilla + modded), filter and paging ---
            bossGrid = new BossGrid();
            bossGrid.Left.Set(20, 0);
            bossGrid.Top.Set(0, 0);
            bossGrid.OnSelect = entry =>
            {
                selectedBoss = entry;
                string from = entry.Source == "Vanilla" ? "" : " (" + entry.Source + ")";
                selectedBossText.SetText("Selected: " + Truncate(entry.Name, 24) + from);
            };
            dropPanel.Append(bossGrid);

            sourceBtn = UIHelpers.MakeButton(dropPanel, "Source: All", 20, 326, 190, CycleSource);
            UIHelpers.MakeButton(dropPanel, "<", 220, 326, 36, () => { bossGrid.ChangePage(-1); UpdateBossPageText(); });
            UIHelpers.MakeButton(dropPanel, ">", 260, 326, 36, () => { bossGrid.ChangePage(1); UpdateBossPageText(); });
            bossPageText = AddText(dropPanel, "", 306, 332, 0.8f);

            selectedBossText = AddText(dropPanel, "", 20, 362, 0.85f);

            AddText(dropPanel, "Drop chance %", 20, 398, 0.85f);
            chanceBox = new UIInput("25", true, true, 6);
            chanceBox.Left.Set(150, 0);
            chanceBox.Top.Set(392, 0);
            chanceBox.Width.Set(80, 0);
            chanceBox.Height.Set(30, 0);
            dropPanel.Append(chanceBox);

            string[] quick = { "1", "10", "25", "50", "100" };
            for (int i = 0; i < quick.Length; i++)
            {
                string value = quick[i];
                UIHelpers.MakeButton(dropPanel, value + "%", 240 + i * 48, 392, 44, () => chanceBox.Text = value);
            }

            UIHelpers.MakeButton(dropPanel, "Add drop", 20, 436, 200, AddDrop);
            AddText(dropPanel, "The chance is rolled once per kill.", 240, 442, 0.75f);

            // --- right: current drops ---
            AddText(dropPanel, "Drops from", 500, 6, 1f);

            dropList = new UIElement();
            dropList.Left.Set(500, 0);
            dropList.Top.Set(42, 0);
            dropList.Width.Set(290, 0);
            dropList.Height.Set(340, 0);
            dropPanel.Append(dropList);

            AddText(dropPanel, "Any mob: type a name, pick from the list", 500, 392, 0.75f);
            otherNpcBox = new UIInput("e.g. Zombie, Slime, MyMod/Mob", false, false, 40);
            otherNpcBox.Left.Set(500, 0);
            otherNpcBox.Top.Set(418, 0);
            otherNpcBox.Width.Set(190, 0);
            otherNpcBox.Height.Set(30, 0);
            dropPanel.Append(otherNpcBox);
            UIHelpers.MakeButton(dropPanel, "Add", 698, 418, 92, AddDrop);

            // Added last so the dropdown draws on top of everything else in this panel.
            suggest = new SuggestionList();
            suggest.Left.Set(500, 0);
            suggest.OnPick = PickSuggestion;
            dropPanel.Append(suggest);
        }

        UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            parent.Append(t);
            return t;
        }

        static void AddSubPanel(UIElement parent, float x, float y, float w, float h)
        {
            var p = new UIPanel();
            p.Left.Set(x, 0);
            p.Top.Set(y, 0);
            p.Width.Set(w, 0);
            p.Height.Set(h, 0);
            p.SetPadding(0);
            p.BackgroundColor = new Color(18, 26, 60) * 0.9f;
            parent.Append(p);
        }

        void SwitchTab()
        {
            HideSuggestions();
            HideShopSuggestions();
            root.RemoveChild(recipePanel);
            root.RemoveChild(dropPanel);
            root.RemoveChild(shopPanel);
            root.Append(tab == 0 ? recipePanel : tab == 1 ? dropPanel : shopPanel);

            tabRecipeBtn.BorderColor = tab == 0 ? Color.Gold : Color.Black;
            tabDropBtn.BorderColor = tab == 1 ? Color.Gold : Color.Black;
            tabShopBtn.BorderColor = tab == 2 ? Color.Gold : Color.Black;
        }

        // ---------- shops ----------

        void BuildShopTab()
        {
            shopPanel = new UIElement();
            shopPanel.Width.Set(820, 0);
            shopPanel.Height.Set(480, 0);
            shopPanel.Top.Set(80, 0);

            AddSubPanel(shopPanel, 490, 0, 310, 470);

            // --- left: shopkeepers (vanilla and modded town NPCs) ---
            shopGrid = new BossGrid();
            shopGrid.Left.Set(20, 0);
            shopGrid.Top.Set(0, 0);
            shopGrid.OnSelect = entry =>
            {
                selectedShop = entry;
                string from = entry.Source == "Vanilla" ? "" : " (" + entry.Source + ")";
                selectedShopText.SetText("Selected: " + Truncate(entry.Name, 24) + from);
            };
            shopPanel.Append(shopGrid);

            UIHelpers.MakeButton(shopPanel, "<", 20, 326, 36, () => { shopGrid.ChangePage(-1); UpdateShopPageText(); });
            UIHelpers.MakeButton(shopPanel, ">", 60, 326, 36, () => { shopGrid.ChangePage(1); UpdateShopPageText(); });
            shopPageText = AddText(shopPanel, "", 106, 332, 0.8f);

            selectedShopText = AddText(shopPanel, "", 20, 362, 0.85f);

            AddText(shopPanel, "Price", 20, 398, 0.85f);
            goldBox = new UIInput("0", true, false, 5);
            goldBox.Left.Set(80, 0);
            goldBox.Top.Set(392, 0);
            goldBox.Width.Set(64, 0);
            goldBox.Height.Set(30, 0);
            shopPanel.Append(goldBox);
            AddText(shopPanel, "gold", 150, 398, 0.8f);
            silverBox = new UIInput("0", true, false, 2);
            silverBox.Left.Set(196, 0);
            silverBox.Top.Set(392, 0);
            silverBox.Width.Set(50, 0);
            silverBox.Height.Set(30, 0);
            shopPanel.Append(silverBox);
            AddText(shopPanel, "silver", 252, 398, 0.8f);
            AddText(shopPanel, "(both 0 = item's value)", 310, 400, 0.7f);

            whenBtn = UIHelpers.MakeButton(shopPanel, "When: Always", 20, 436, 240, () => CycleCondition(1));
            whenBtn.OnRightClick += (_, _) => CycleCondition(-1);
            UIHelpers.MakeButton(shopPanel, "Add to shop", 270, 436, 210, AddShop);

            // --- right: who sells it ---
            AddText(shopPanel, "Sold by", 500, 6, 1f);

            shopList = new UIElement();
            shopList.Left.Set(500, 0);
            shopList.Top.Set(42, 0);
            shopList.Width.Set(290, 0);
            shopList.Height.Set(340, 0);
            shopPanel.Append(shopList);

            AddText(shopPanel, "Other NPC: type a name, pick from the list", 500, 392, 0.75f);
            otherShopBox = new UIInput("e.g. Merchant, MyMod/Shopkeeper", false, false, 40);
            otherShopBox.Left.Set(500, 0);
            otherShopBox.Top.Set(418, 0);
            otherShopBox.Width.Set(190, 0);
            otherShopBox.Height.Set(30, 0);
            shopPanel.Append(otherShopBox);
            UIHelpers.MakeButton(shopPanel, "Add", 698, 418, 92, AddShop);

            // Added last so the dropdown draws on top.
            shopSuggest = new SuggestionList();
            shopSuggest.Left.Set(500, 0);
            shopSuggest.OnPick = entry =>
            {
                otherShopChoice = entry;
                otherShopChoiceText = entry.Name;
                otherShopBox.Text = entry.Name;
                lastShopSuggestText = "";
                HideShopSuggestions();
                SetStatus($"Picked {entry.Name}. Set a price and when it's in stock, then press Add.");
            };
            shopPanel.Append(shopSuggest);
        }

        void UpdateShopPageText() =>
            shopPageText?.SetText($"Page {shopGrid.Page + 1}/{shopGrid.PageCount}  ({shopGrid.Entries.Count} shopkeepers)");

        void CycleCondition(int delta)
        {
            int n = ShopConditions.Names.Length;
            shopCondition = (shopCondition + delta + n) % n;
            UpdateWhenText();
        }

        void UpdateWhenText() =>
            UIHelpers.SetButtonText(whenBtn, "When: " + ShopConditions.Names[shopCondition], 240);

        void HideShopSuggestions()
        {
            if (shopSuggest != null && shopSuggest.Entries.Count > 0)
                shopSuggest.SetEntries(new List<BossEntry>(), 190, 414);
        }

        void UpdateShopSuggestions()
        {
            string text = otherShopBox.Text.Trim();
            bool show = text.Length > 0 && (otherShopBox.Focused || shopSuggest.IsMouseHovering)
                && !(otherShopChoice != null && text == otherShopChoiceText);
            if (!show)
            {
                HideShopSuggestions();
                lastShopSuggestText = "";
                return;
            }
            if (text != lastShopSuggestText)
            {
                lastShopSuggestText = text;
                otherShopChoice = null;
                shopSuggest.SetEntries(NpcCatalog.Search(text, 6), 190, 414);
            }
        }

        static string PriceText(int copper, ItemDefinition def)
        {
            if (copper <= 0)
                return def != null && def.Value > 0 ? "Item value (" + CoinText(def.Value) + ")" : "Free (item value is 0)";
            return CoinText(copper);
        }

        static string CoinText(int copper)
        {
            int plat = copper / 1_000_000, gold = copper / 10_000 % 100, silver = copper / 100 % 100, cop = copper % 100;
            var parts = new List<string>();
            if (plat > 0) parts.Add(plat + "p");
            if (gold > 0) parts.Add(gold + "g");
            if (silver > 0) parts.Add(silver + "s");
            if (cop > 0 || parts.Count == 0) parts.Add(cop + "c");
            return string.Join(" ", parts);
        }

        void AddShop()
        {
            var def = Def;
            if (def == null) return;
            def.ShopEntries ??= new List<ShopEntry>();

            BossEntry entry;
            string other = otherShopBox.Text.Trim();
            if (other.Length > 0)
            {
                entry = otherShopChoice != null && other == otherShopChoiceText ? otherShopChoice : BossCatalog.Find(other);
                if (entry == null)
                {
                    SetStatus($"Could not find an NPC called \"{other}\". Is its mod enabled?");
                    return;
                }
            }
            else if (selectedShop != null)
                entry = selectedShop;
            else
            {
                SetStatus("Click a shopkeeper first (or type another NPC).");
                return;
            }

            int gold = int.TryParse(goldBox.Text, out int g) ? Math.Clamp(g, 0, 99_999) : 0;
            int silver = int.TryParse(silverBox.Text, out int sv) ? Math.Clamp(sv, 0, 99) : 0;
            int price = gold * 10_000 + silver * 100;

            var existing = def.ShopEntries.Find(e => BossCatalog.SameTarget(e, entry));
            if (existing != null)
            {
                existing.Price = price;
                existing.Condition = shopCondition;
            }
            else
            {
                if (def.ShopEntries.Count >= MaxShops)
                {
                    SetStatus($"Up to {MaxShops} shops per item.");
                    return;
                }
                def.ShopEntries.Add(new ShopEntry { NpcId = Math.Max(0, entry.Type), NpcKey = entry.Key, Price = price, Condition = shopCondition });
            }

            otherShopBox.Text = "";
            otherShopChoice = null;
            otherShopChoiceText = "";
            HideShopSuggestions();
            string when = shopCondition == 0 ? "" : " (" + ShopConditions.Names[shopCondition].ToLowerInvariant() + ")";
            SetStatus($"{entry.Name} now sells this for {PriceText(price, def)}{when}.");
            ItemStore.Save();
            RefreshAll();
        }

        void RefreshShops(ItemDefinition def)
        {
            shopList.RemoveAllChildren();
            def.ShopEntries ??= new List<ShopEntry>();

            if (def.ShopEntries.Count == 0)
            {
                AddText(shopList, "Not sold anywhere yet.", 0, 0, 0.85f);
                AddText(shopList, "Pick a shopkeeper on the left and press Add.", 0, 24, 0.75f);
                return;
            }

            for (int i = 0; i < def.ShopEntries.Count; i++)
            {
                var shop = def.ShopEntries[i];
                float y = i * 34;

                string name = BossCatalog.DescribeDrop(shop, out int npcType);
                var icon = new NpcIconElement(npcType, 28);
                icon.Left.Set(0, 0);
                icon.Top.Set(y + 1, 0);
                shopList.Append(icon);

                AddText(shopList, Truncate(name, 20), 34, y, 0.8f);
                string sub = PriceText(shop.Price, def);
                if (shop.Condition > 0)
                    sub += " - " + ShopConditions.Names[Math.Clamp(shop.Condition, 0, ShopConditions.Names.Length - 1)];
                AddText(shopList, Truncate(sub, 34), 34, y + 17, 0.65f);

                var captured = shop;
                UIHelpers.MakeButton(shopList, "X", 262, y, 28, () =>
                {
                    def.ShopEntries.Remove(captured);
                    ItemStore.Save();
                    RefreshAll();
                });
            }
        }

        // ---------- crafting ----------

        void UpdatePageText()
        {
            pageText.SetText($"Page {grid.Page + 1}/{grid.PageCount}  ({grid.Items.Count} items)");
        }

        void AdjustQty(int delta)
        {
            int q = int.TryParse(qtyBox.Text, out int v) ? v : 1;
            qtyBox.Text = Math.Clamp(q + delta, 1, 9999).ToString();
        }

        void AddIngredient()
        {
            var def = Def;
            if (def == null) return;

            if (selectedItem <= 0)
            {
                SetStatus("Click an item in the grid first.");
                return;
            }

            int qty = int.TryParse(qtyBox.Text, out int q) ? Math.Clamp(q, 1, 9999) : 1;

            var existing = def.RecipeIngredients.Find(i => i.ItemId == selectedItem);
            if (existing != null)
            {
                existing.Stack = Math.Min(9999, existing.Stack + qty);
            }
            else
            {
                if (def.RecipeIngredients.Count >= MaxIngredients)
                {
                    SetStatus($"A recipe can have up to {MaxIngredients} different ingredients.");
                    return;
                }
                def.RecipeIngredients.Add(new RecipeIngredient { ItemId = selectedItem, Stack = qty });
            }

            SetStatus($"Added {qty}x {Terraria.Lang.GetItemNameValue(selectedItem)}.");
            CommitRecipe();
        }

        void CycleStation()
        {
            var def = Def;
            if (def == null) return;

            int index = StationIndex(def.RecipeTileId);
            index = (index + 1) % Stations.Length;
            def.RecipeTileId = Stations[index].Tile;
            CommitRecipe();
        }

        static int StationIndex(int tile)
        {
            for (int i = 0; i < Stations.Length; i++)
                if (Stations[i].Tile == tile)
                    return i;
            return 1; // unknown tile: treat as Work Bench
        }

        void CommitRecipe()
        {
            ItemStore.Save();
            LootSystem.SyncRecipe(editingSlot);
            RefreshAll();
        }

        // ---------- drops ----------

        void CycleSource()
        {
            sourceIndex++;
            ApplyBossFilter();
        }

        void ApplyBossFilter()
        {
            sources = BossCatalog.Sources();
            sourceIndex = sourceIndex % sources.Count;

            string source = sources[sourceIndex];
            bossGrid.SetEntries(BossCatalog.Filter(source));
            UIHelpers.SetButtonText(sourceBtn, "Source: " + Truncate(source, 16), 190);
            UpdateBossPageText();
        }

        void UpdateBossPageText()
        {
            bossPageText.SetText($"Page {bossGrid.Page + 1}/{bossGrid.PageCount}  ({bossGrid.Entries.Count})");
        }

        void AddDrop()
        {
            var def = Def;
            if (def == null) return;

            BossEntry entry;
            string other = otherNpcBox.Text.Trim();
            if (other.Length > 0)
            {
                entry = otherChoice != null && other == otherChoiceText ? otherChoice : BossCatalog.Find(other);
                if (entry == null)
                {
                    SetStatus($"Could not find an NPC called \"{other}\". Is its mod enabled?");
                    return;
                }
            }
            else if (selectedBoss != null)
            {
                entry = selectedBoss;
            }
            else
            {
                SetStatus("Click a boss first (or type another NPC).");
                return;
            }

            float percent = float.TryParse(chanceBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float p) ? p : 25f;
            float chance = Math.Clamp(percent, 0.01f, 100f) / 100f;

            var existing = def.NpcDrops.Find(d => BossCatalog.SameTarget(d, entry));
            if (existing != null)
            {
                existing.Chance = chance;
            }
            else
            {
                if (def.NpcDrops.Count >= MaxDrops)
                {
                    SetStatus($"Up to {MaxDrops} drop sources per item.");
                    return;
                }
                // Modded NPCs are saved by name (Key); the number is only valid for this mod setup.
                def.NpcDrops.Add(new NpcDrop { NpcId = entry.Type, NpcKey = entry.Key, Chance = chance });
            }

            otherNpcBox.Text = "";
            otherChoice = null;
            otherChoiceText = "";
            HideSuggestions();
            SetStatus($"{entry.Name} will drop this at {chance * 100f:0.##}%.");
            ItemStore.Save();
            RefreshAll();
        }

        // ---------- lists ----------

        void RefreshAll()
        {
            var def = Def;
            subtitle.SetText(def != null ? $"Editing: {def.Name}" : "");

            if (def == null) return;

            RefreshIngredients(def);
            RefreshDrops(def);
            RefreshShops(def);

            int idx = StationIndex(def.RecipeTileId);
            UIHelpers.SetButtonText(stationBtn, "Station: " + Stations[idx].Name, 290);
        }

        void RefreshIngredients(ItemDefinition def)
        {
            ingredientList.RemoveAllChildren();

            if (def.RecipeIngredients.Count == 0)
            {
                AddText(ingredientList, "No ingredients yet.", 0, 0, 0.85f);
                AddText(ingredientList, "Without any, the item can't be crafted.", 0, 24, 0.75f);
                return;
            }

            for (int i = 0; i < def.RecipeIngredients.Count; i++)
            {
                var ing = def.RecipeIngredients[i];
                float y = i * 34;

                var icon = new ItemIconElement(ing.ItemId, 28);
                icon.Left.Set(0, 0);
                icon.Top.Set(y + 1, 0);
                ingredientList.Append(icon);

                AddText(ingredientList, Truncate(Terraria.Lang.GetItemNameValue(ing.ItemId), 14), 34, y + 7, 0.85f);
                AddText(ingredientList, "x" + ing.Stack, 176, y + 7, 0.85f);

                var captured = ing;
                UIHelpers.MakeButton(ingredientList, "-", 210, y, 26, () => { captured.Stack = Math.Max(1, captured.Stack - 1); CommitRecipe(); });
                UIHelpers.MakeButton(ingredientList, "+", 238, y, 26, () => { captured.Stack = Math.Min(9999, captured.Stack + 1); CommitRecipe(); });
                UIHelpers.MakeButton(ingredientList, "X", 266, y, 24, () => { def.RecipeIngredients.Remove(captured); CommitRecipe(); });
            }
        }

        void RefreshDrops(ItemDefinition def)
        {
            dropList.RemoveAllChildren();

            if (def.NpcDrops.Count == 0)
            {
                AddText(dropList, "No drop sources yet.", 0, 0, 0.85f);
                AddText(dropList, "Pick a boss on the left and press Add.", 0, 24, 0.75f);
                return;
            }

            for (int i = 0; i < def.NpcDrops.Count; i++)
            {
                var drop = def.NpcDrops[i];
                float y = i * 34;

                string dropName = BossCatalog.DescribeDrop(drop, out int dropType);
                var icon = new NpcIconElement(dropType, 28);
                icon.Left.Set(0, 0);
                icon.Top.Set(y + 1, 0);
                dropList.Append(icon);

                AddText(dropList, Truncate(dropName, 14), 34, y + 7, 0.85f);
                AddText(dropList, (drop.Chance * 100f).ToString("0.##", CultureInfo.InvariantCulture) + "%", 196, y + 7, 0.85f);

                var captured = drop;
                UIHelpers.MakeButton(dropList, "X", 262, y, 28, () =>
                {
                    def.NpcDrops.Remove(captured);
                    ItemStore.Save();
                    RefreshAll();
                });
            }
        }

        static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 1) + "..";

        void SetStatus(string text) => status?.SetText(text);
    }
}
