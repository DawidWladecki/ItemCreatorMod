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

namespace ItemCreatorMod
{
    /// <summary>
    /// Armour editor for one helmet, chestplate or leggings: defense, the vanilla piece whose worn look it borrows,
    /// bonuses while worn, and the set it belongs to with the set bonus. The set bonus is shared: saving here
    /// copies it to every piece with the same set name.
    /// </summary>
    public class ArmorState : UIState
    {
        public const int MaxBonuses = 4;

        UIPanel root;
        UIText subtitle, status, lookName, setHeadText, setChestText, setLegsText;
        UIInput defenseBox, lookBox, setBox, setTextBox;
        ItemIconElement lookIcon;
        SuggestionList lookSuggest;
        UIElement pieceListHost, setListHost;
        UITextPanel<string> shadowBtn;

        readonly List<StatBonus> pieceBonuses = new List<StatBonus>();
        readonly List<StatBonus> setBonuses = new List<StatBonus>();
        readonly List<UIInput> pieceBoxes = new List<UIInput>();
        readonly List<UIInput> setBoxes = new List<UIInput>();

        int editingSlot = -1;
        SearchPicker piecePicker, setPicker, vanillaPicker;

        // Vanilla 1.4.4 set bonuses, ready to load. Stats are indexes into ArmorStats.Names.
        static readonly (string Name, string Icon, string Text, (int Stat, float Amount)[] Bonuses, bool Shadow)[] VanillaSets =
        {
            ("Hallowed", "HallowedPlateMail", "Holy Protection", new[] { (18, 1f) }, false),
            ("Chlorophyte", "ChlorophytePlateMail", "Summons a leaf crystal", new[] { (19, 1f) }, false),
            ("Spectre (hood)", "SpectreHood", "Magic hits heal you and your allies", new[] { (20, 1f), (3, -40f) }, false),
            ("Spectre (mask)", "SpectreMask", "Magic hits release damaging spirits", new[] { (21, 1f) }, false),
            ("Shroomite", "ShroomiteBreastplate", "Stealth while standing still", new[] { (22, 1f) }, false),
            ("Frost", "FrostBreastplate", "Attacks inflict Frostburn", new[] { (23, 1f) }, false),
            ("Molten", "MoltenBreastplate", "Burning melee attacks", new[] { (1, 17f), (24, 1f), (29, 1f) }, true),
            ("Crimson", "CrimsonScalemail", "Greatly increased life regeneration", new[] { (25, 1f) }, false),
            ("Meteor", "MeteorSuit", "The Space Gun costs no mana", new[] { (26, 1f) }, false),
            ("Turtle", "TurtleScaleMail", "Attackers take double damage", new[] { (27, 100f), (14, 15f) }, false),
            ("Titanium", "TitaniumBreastplate", "Hits create protective shards", new[] { (28, 1f) }, false),
            ("Shadow", "ShadowScalemail", "15% increased movement speed", new[] { (7, 15f) }, true),
            ("Jungle", "JungleShirt", "16% reduced mana cost", new[] { (11, 16f) }, false),
            ("Mining", "MiningShirt", "Find treasure and spot dangers", new[] { (30, 1f), (31, 1f) }, false),
            ("Ninja", "NinjaShirt", "A chance to dodge attacks", new[] { (33, 1f), (7, 20f) }, false),
        };
        int lookId;
        string lookText = "", lastLookSuggest = "", lastSetName = "";
        bool shadows, built;

        ItemDefinition Def => editingSlot >= 0 && editingSlot < ItemStore.MaxSlots ? ItemStore.Slots[editingSlot] : null;

        public override void OnInitialize() => Build();

        public void Open(int slot)
        {
            editingSlot = slot;
            Build();
            var def = Def;
            if (def == null) return;
            ArmorDef a = def.Armor ?? (def.Armor = new ArmorDef());

            subtitle.SetText($"Editing: {def.Name} ({ItemKinds.Normalise(def.Kind)})");
            defenseBox.Text = a.Defense.ToString();
            SetLook(a.LookItemId > 0 ? a.LookItemId : ItemKinds.DefaultLook(def.Kind));

            pieceBonuses.Clear();
            pieceBonuses.AddRange((a.Bonuses ?? new List<StatBonus>()).Where(b => b != null).Select(b => b.Clone()));

            setBox.Text = a.SetName ?? "";
            lastSetName = setBox.Text.Trim();
            LoadSetFields(a);

            RebuildRows();
            UpdateSetPieces();
            SetStatus("Press Save armour to keep changes. Worn pieces update straight away.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;
            if (!built) return;

            UpdateLookSuggestions();
            piecePicker.Update();
            setPicker.Update();
            vanillaPicker.Update();

            // Typing the name of a set that already exists brings in that set's bonus, so it isn't wiped on save.
            string setName = setBox.Text.Trim();
            if (setName != lastSetName)
            {
                lastSetName = setName;
                int other = ArmorSets.Pieces(setName).FirstOrDefault(s => s != editingSlot && ItemStore.Slots[s]?.Armor != null, -1);
                if (other >= 0)
                {
                    LoadSetFields(ItemStore.Slots[other].Armor);
                    RebuildRows();
                    SetStatus($"Loaded the \"{setName}\" set's bonus from {ItemStore.Slots[other].Name}.");
                }
                UpdateSetPieces();
            }
        }

        void LoadSetFields(ArmorDef a)
        {
            setBonuses.Clear();
            setBonuses.AddRange((a.SetBonuses ?? new List<StatBonus>()).Where(b => b != null).Select(b => b.Clone()));
            setTextBox.Text = a.SetBonusText ?? "";
            shadows = a.SetShadows;
            UpdateShadowText();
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

            AddText(root, "Armour", 20, 14, 1.2f);
            subtitle = AddText(root, "", 20, 48, 0.85f);
            UIHelpers.MakeButton(root, "Done", 710, 10, 90, () => ModContent.GetInstance<UISystem>().ReturnToCreator());
            status = AddText(root, "", 20, 552, 0.8f);

            var content = new UIElement();
            content.Width.Set(820, 0);
            content.Height.Set(480, 0);
            content.Top.Set(80, 0);
            root.Append(content);

            var sub = new UIPanel();
            sub.Left.Set(410, 0);
            sub.Width.Set(390, 0);
            sub.Height.Set(470, 0);
            sub.SetPadding(0);
            sub.BackgroundColor = new Color(18, 26, 60) * 0.9f;
            content.Append(sub);

            // --- left: this piece ---
            AddText(content, "This piece", 20, 0, 0.9f);
            AddText(content, "Defense", 20, 34, 0.85f);
            defenseBox = Box(content, 120, 28, 80, "5", true, false, 3);

            AddText(content, "Worn look", 20, 74, 0.85f);
            lookBox = Box(content, 120, 68, 200, "Type an armour name...", false, false, 40);
            lookIcon = new ItemIconElement(0, 36);
            lookIcon.Left.Set(334, 0);
            lookIcon.Top.Set(64, 0);
            content.Append(lookIcon);
            lookName = AddText(content, "", 120, 102, 0.7f);

            AddText(content, "Bonuses while worn", 20, 130, 0.85f);
            piecePicker = new SearchPicker(content, 180, 124, 210, "add: damage, life, speed...", 20, 370, false,
                q => SearchPicker.SearchStats(q), e => AddBonus(pieceBonuses, e.Type));
            Hints.Attach(piecePicker.Box, "Add a stat or ability this piece gives while it's worn. Click to see them all, or type what you want, e.g. \"damage\", \"life\", \"speed\" or \"jump\", and pick one.");
            pieceListHost = new UIElement();
            pieceListHost.Left.Set(20, 0);
            pieceListHost.Top.Set(162, 0);
            pieceListHost.Width.Set(370, 0);
            pieceListHost.Height.Set(MaxBonuses * 36, 0);
            content.Append(pieceListHost);

            AddText(content, "Hover a stat to see what it does; X removes it.", 20, 314, 0.75f);
            AddText(content, "Amounts can be negative, e.g. -10 move speed.", 20, 332, 0.75f);
            AddText(content, "Worn look: armour on the player is borrowed from a", 20, 356, 0.75f);
            AddText(content, "vanilla piece. The item's icon is its own sprite.", 20, 374, 0.75f);
            AddText(content, "Three pieces of one vanilla set also give that", 20, 398, 0.75f);
            AddText(content, "set's vanilla bonus, so mix looks to avoid it.", 20, 416, 0.75f);

            Hints.Attach(UIHelpers.MakeButton(content, "Save armour", 20, 440, 200, Save), "Saves this piece. The set bonus is copied to every piece in the set. Worn armour updates straight away.");

            // --- right: the set ---
            AddText(content, "Armour set", 420, 0, 0.9f);
            AddText(content, "Set name", 420, 34, 0.85f);
            setBox = Box(content, 510, 28, 280, "e.g. Frost (empty = no set)", false, false, 40);
            setHeadText = AddText(content, "", 420, 66, 0.72f);
            setChestText = AddText(content, "", 420, 84, 0.72f);
            setLegsText = AddText(content, "", 420, 102, 0.72f);

            AddText(content, "Set bonus", 420, 130, 0.85f);
            setPicker = new SearchPicker(content, 620, 124, 170, "add: dodge, regen...", 420, 370, false,
                q => SearchPicker.SearchStats(q), e => AddBonus(setBonuses, e.Type));
            Hints.Attach(setPicker.Box, "Add a stat or ability the set gives when the helmet, chestplate and leggings are all worn together. Click to see them all, or type to search.");
            setListHost = new UIElement();
            setListHost.Left.Set(420, 0);
            setListHost.Top.Set(162, 0);
            setListHost.Width.Set(370, 0);
            setListHost.Height.Set(MaxBonuses * 36, 0);
            content.Append(setListHost);

            AddText(content, "Bonus text", 420, 320, 0.85f);
            setTextBox = Box(content, 510, 314, 280, "Optional, shown above the bonuses", false, false, 200);
            shadowBtn = UIHelpers.MakeButton(content, "Shadow effect: Off", 420, 354, 220, () => { shadows = !shadows; UpdateShadowText(); });
            vanillaPicker = new SearchPicker(content, 646, 354, 144, "vanilla set...", 420, 370, true,
                SearchVanillaSets, e => LoadVanillaSet(e.Type),
                (sb, e, c, size) => IconDraw.Item(sb, AttackPresets.ItemIdByName(VanillaSets[Math.Clamp(e.Type, 0, VanillaSets.Length - 1)].Icon), c, size));
            Hints.Attach(vanillaPicker.Box, "Loads a vanilla armour set's bonus: Hallowed, Chlorophyte, Spectre, Shroomite, Frost, Molten, Crimson, Meteor, Turtle, Titanium, Shadow, Jungle, Mining or Ninja.\nClick to see them all, or type to search. You can change anything afterwards.");

            AddText(content, "Pieces with the same set name form a set. The set", 420, 398, 0.75f);
            AddText(content, "bonus is shared: saving copies it to every piece.", 420, 416, 0.75f);

            // Added last so the dropdown draws on top.
            lookSuggest = new SuggestionList();
            lookSuggest.Left.Set(120, 0);
            lookSuggest.DrawIcon = (sb, e, c, size) => IconDraw.Item(sb, e.Type, c, size);
            lookSuggest.OnPick = e => { SetLook(e.Type); lookSuggest.SetEntriesBelow(new List<BossEntry>(), 260, 98); };
            content.Append(lookSuggest);
            content.Append(piecePicker.List);
            content.Append(setPicker.List);
            content.Append(vanillaPicker.List);

            Hints.Attach(defenseBox, "How much this piece protects you. Each point takes some damage off every hit you take.\nFor comparison: Iron Chainmail 3, Hallowed Plate Mail 15, Solar Flare Breastplate 29.");
            Hints.Attach(lookBox, "What the piece looks like on your character, borrowed from a vanilla armour piece. Type a name and pick from the list.\nThe item's icon in your inventory is still its own sprite.");
            Hints.Attach(setBox, "Pieces with the same set name form a set. Wear the helmet, chestplate and leggings together to get the set bonus.");
            Hints.Attach(setTextBox, "Optional description shown after \"Set bonus:\". The actual bonuses are always listed under it.");
            Hints.Attach(shadowBtn, "With the full set on, your character leaves a faint afterimage as they move, like Shadow or Molten armour.");
        }

        static UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            parent.Append(t);
            return t;
        }

        static UIInput Box(UIElement parent, float x, float y, float w, string placeholder, bool numeric, bool dec, int max)
        {
            var box = new UIInput(placeholder, numeric, dec, max);
            box.Left.Set(x, 0);
            box.Top.Set(y, 0);
            box.Width.Set(w, 0);
            box.Height.Set(30, 0);
            parent.Append(box);
            return box;
        }

        // ---------- worn look ----------

        /// <summary>Does this vanilla item have a worn look for this kind of piece?</summary>
        bool FitsKind(int id)
        {
            var def = Def;
            if (def == null || ContentSamples.ItemsByType == null || !ContentSamples.ItemsByType.TryGetValue(id, out Item sample) || sample == null)
                return false;
            if (ItemKinds.IsHelmet(def.Kind)) return sample.headSlot > 0;
            if (ItemKinds.IsChest(def.Kind)) return sample.bodySlot > 0;
            return sample.legSlot > 0;
        }

        void SetLook(int id)
        {
            lookId = Math.Clamp(id, 1, ItemID.Count - 1);
            lookText = Lang.GetItemNameValue(lookId);
            lookBox.Text = lookText;
            lastLookSuggest = lookText;
            lookIcon.Id = lookId;
            lookName.SetText(FitsKind(lookId) ? "" : "That item has no worn look for this piece; a default is used.");
        }

        void UpdateLookSuggestions()
        {
            string text = lookBox.Text.Trim();
            bool show = text.Length > 0 && (lookBox.Focused || lookSuggest.IsMouseHovering) && text != lookText;
            if (!show)
            {
                if (lookSuggest.Entries.Count > 0)
                    lookSuggest.SetEntriesBelow(new List<BossEntry>(), 260, 98);
                lastLookSuggest = "";
                return;
            }
            if (text == lastLookSuggest) return;
            lastLookSuggest = text;

            var list = new List<BossEntry>();
            foreach (int id in ItemCatalog.Search(text))
            {
                if (!FitsKind(id)) continue;
                list.Add(new BossEntry { Type = id, Name = Lang.GetItemNameValue(id) });
                if (list.Count >= 6) break;
            }
            lookSuggest.SetEntriesBelow(list, 260, 98);
        }

        // ---------- bonus rows ----------

        void SyncAmounts()
        {
            for (int i = 0; i < pieceBonuses.Count && i < pieceBoxes.Count; i++)
                pieceBonuses[i].Amount = ParseFloat(pieceBoxes[i], pieceBonuses[i].Amount);
            for (int i = 0; i < setBonuses.Count && i < setBoxes.Count; i++)
                setBonuses[i].Amount = ParseFloat(setBoxes[i], setBonuses[i].Amount);
        }

        void AddBonus(List<StatBonus> list, int stat)
        {
            SyncAmounts();
            if (list.Count >= MaxBonuses)
            {
                SetStatus($"Up to {MaxBonuses} bonuses each.");
                return;
            }
            stat = Math.Clamp(stat, 0, ArmorStats.Count - 1);
            list.Add(new StatBonus { Stat = stat, Amount = ArmorStats.IsSwitch(stat) ? 1f : 5f });
            RebuildRows();
        }

        List<BossEntry> SearchVanillaSets(string query)
        {
            var list = new List<BossEntry>();
            for (int i = 0; i < VanillaSets.Length && list.Count < 10; i++)
            {
                var set = VanillaSets[i];
                string what = string.Join(", ", ArmorStats.Lines(set.Bonuses.Select(x => new StatBonus { Stat = x.Stat, Amount = x.Amount })));
                if (SearchPicker.Matches(query, set.Name + " " + what))
                    list.Add(new BossEntry { Type = i, Name = set.Name, Detail = what });
            }
            return list;
        }

        void RebuildRows()
        {
            BuildRows(pieceListHost, pieceBonuses, pieceBoxes);
            BuildRows(setListHost, setBonuses, setBoxes);
        }

        void BuildRows(UIElement host, List<StatBonus> list, List<UIInput> boxes)
        {
            host.RemoveAllChildren();
            boxes.Clear();

            if (list.Count == 0)
            {
                AddText(host, "None. Search above to add one.", 0, 6, 0.8f);
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                StatBonus b = list[i];
                float y = i * 36;

                var label = new UITextPanel<string>(ArmorStats.Names[Math.Clamp(b.Stat, 0, ArmorStats.Count - 1)], 0.85f);
                label.Left.Set(0, 0);
                label.Top.Set(y, 0);
                label.Width.Set(200, 0);
                label.Height.Set(30, 0);
                label.PaddingTop = 6;
                host.Append(label);
                Hints.Attach(label, ArmorStats.Describe(new StatBonus { Stat = b.Stat, Amount = ArmorStats.IsSwitch(b.Stat) ? 0f : 10f })
                    + (ArmorStats.IsSwitch(b.Stat) ? "\n(On or off, so it has no amount.)" : "\n(Shown with an amount of 10; type your own on the right.)"));

                var amount = Box(host, 206, y, 80, ArmorStats.IsSwitch(b.Stat) ? "-" : "0", true, true, 7);
                amount.AllowNegative = true;
                amount.Text = ArmorStats.IsSwitch(b.Stat) ? "" : b.Amount.ToString("0.##", CultureInfo.InvariantCulture);
                boxes.Add(amount);

                UIHelpers.MakeButton(host, "X", 292, y, 30, () =>
                {
                    SyncAmounts();
                    list.Remove(b);
                    RebuildRows();
                });
            }
        }

        // ---------- set ----------

        void LoadVanillaSet(int index)
        {
            SyncAmounts();
            var set = VanillaSets[Math.Clamp(index, 0, VanillaSets.Length - 1)];

            setBonuses.Clear();
            foreach (var (stat, amount) in set.Bonuses)
                setBonuses.Add(new StatBonus { Stat = Math.Clamp(stat, 0, ArmorStats.Count - 1), Amount = amount });
            setTextBox.Text = set.Text;
            shadows = set.Shadow;
            UpdateShadowText();
            RebuildRows();
            SetStatus($"Loaded the {set.Name} set bonus. Change anything you like, then press Save armour.");
        }

        void UpdateShadowText()
        {
            UIHelpers.SetButtonText(shadowBtn, "Shadow effect: " + (shadows ? "On" : "Off"), 220);
            shadowBtn.BorderColor = shadows ? Color.LimeGreen : Color.Black;
        }

        /// <summary>Lists which of the three pieces exist for the typed set name.</summary>
        void UpdateSetPieces()
        {
            string name = setBox.Text.Trim();
            if (name.Length == 0)
            {
                setHeadText.SetText("Not part of a set.");
                setChestText.SetText("");
                setLegsText.SetText("");
                return;
            }

            var def = Def;
            string head = null, chest = null, legs = null;
            var slots = ArmorSets.Pieces(name);
            if (def != null && !slots.Contains(editingSlot)) slots.Add(editingSlot);
            foreach (int s in slots)
            {
                var d = ItemStore.Slots[s];
                if (d == null) continue;
                if (ItemKinds.IsHelmet(d.Kind)) head ??= d.Name;
                else if (ItemKinds.IsChest(d.Kind)) chest ??= d.Name;
                else if (ItemKinds.IsLegs(d.Kind)) legs ??= d.Name;
            }
            setHeadText.SetText("Helmet: " + (head ?? "(none yet)"));
            setChestText.SetText("Chestplate: " + (chest ?? "(none yet)"));
            setLegsText.SetText("Leggings: " + (legs ?? "(none yet)"));
        }

        // ---------- saving ----------

        void Save()
        {
            var def = Def;
            if (def == null) return;
            SyncAmounts();
            ArmorDef a = def.Armor ?? (def.Armor = new ArmorDef());

            a.Defense = ParseInt(defenseBox, a.Defense, 0, 999);
            int typed = FindExactLook(lookBox.Text);
            if (typed > 0) SetLook(typed);
            a.LookItemId = lookId;
            a.Bonuses = pieceBonuses.Select(b => b.Clone()).ToList();
            a.SetName = setBox.Text.Trim();

            // The set bonus lives on every piece, so whichever piece the game asks gives the same answer.
            var targets = new List<int> { editingSlot };
            if (a.SetName.Length > 0)
                targets.AddRange(ArmorSets.Pieces(a.SetName).Where(s => s != editingSlot));
            foreach (int s in targets)
            {
                ArmorDef t = ItemStore.Slots[s]?.Armor;
                if (t == null) continue;
                t.SetBonuses = setBonuses.Select(b => b.Clone()).ToList();
                t.SetBonusText = setTextBox.Text.Trim();
                t.SetShadows = shadows;
            }

            ItemStore.Save();
            UpdateSetPieces();
            int others = targets.Count - 1;
            SetStatus(others > 0 ? $"Saved. The set bonus was copied to {others} other piece{(others == 1 ? "" : "s")}." : "Saved.");
        }

        int FindExactLook(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return -1;
            foreach (int id in ItemCatalog.Search(text))
                if (FitsKind(id) && string.Equals(Lang.GetItemNameValue(id), text, StringComparison.OrdinalIgnoreCase))
                    return id;
            return -1;
        }

        void SetStatus(string text) => status?.SetText(text);

        static int ParseInt(UIInput box, int fallback, int min, int max) =>
            int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? Math.Clamp(v, min, max) : fallback;

        static float ParseFloat(UIInput box, float fallback) =>
            float.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? Math.Clamp(v, -1000f, 1000f) : fallback;
    }
}
