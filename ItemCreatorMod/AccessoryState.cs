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
    /// Editor for an accessory: its defense and what it does while worn (stats, double jumps, dashes, boots
    /// abilities...). It can also work like any real accessory, vanilla or modded, and the tooltip is previewed live.
    /// </summary>
    public class AccessoryState : UIState
    {
        UIPanel root;
        UIText subtitle, status;
        UIInput defenseBox;
        UIElement listHost, previewHost;
        SearchPicker vanillaPicker, effectPicker;
        UIText loadedText;

        readonly List<StatBonus> bonuses = new List<StatBonus>();
        readonly List<UIInput> boxes = new List<UIInput>();

        int editingSlot = -1;
        bool built;
        string lastPreview = "";

        // "Works like": the real accessory this one copies (0 = none). A modded one is saved by name, so it
        // comes back with its mod; while that mod is off the name is kept and it simply does nothing.
        int copyId;
        string copyKey = "";

        // Every accessory in the game and in the mods that are on, built once when first searched.
        static List<(int Type, string Name, string Source, string Detail, string Search)> all;

        ItemDefinition Def => editingSlot >= 0 && editingSlot < ItemStore.MaxSlots ? ItemStore.Slots[editingSlot] : null;

        public override void OnInitialize() => Build();

        public void Open(int slot)
        {
            editingSlot = slot;
            Build();
            var def = Def;
            if (def == null) return;
            ArmorDef a = def.Armor ?? (def.Armor = new ArmorDef());

            subtitle.SetText("Editing: " + def.Name);
            defenseBox.Text = a.Defense.ToString();
            bonuses.Clear();
            bonuses.AddRange((a.Bonuses ?? new List<StatBonus>()).Where(b => b != null).Select(b => b.Clone()));
            copyId = a.CopyItemId;
            copyKey = a.CopyItemKey ?? "";
            ShowCopy();
            RebuildRows();
            SetStatus("Press Save to keep changes. Worn accessories update straight away.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;
            if (built)
            {
                vanillaPicker.Update();
                effectPicker.Update();
                UpdatePreview();
            }
        }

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

            AddText(root, "Accessory", 20, 14, 1.2f);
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

            // --- left: what it does ---
            AddText(content, "Defense", 20, 6, 0.85f);
            defenseBox = new UIInput("0", true, false, 3);
            defenseBox.Left.Set(120, 0);
            defenseBox.Width.Set(80, 0);
            defenseBox.Height.Set(30, 0);
            content.Append(defenseBox);
            Hints.Attach(defenseBox, "Defense this accessory gives while worn, like a shield. Most accessories give 0; Cobalt Shield gives 1, Ankh Shield 4.");

            AddText(content, "Effects while worn", 20, 52, 0.85f);
            effectPicker = new SearchPicker(content, 180, 46, 210, "add: jump, dash, damage...", 20, 370, false,
                q => SearchPicker.SearchStats(q), e => AddEffect(e.Type));
            Hints.Attach(effectPicker.Box, $"Add an effect. Click to see them all, or type what you want, e.g. \"jump\", \"dash\", \"fly\", \"speed\", \"damage\" or \"immune\", and pick one. Up to {ArmorStats.MaxPerList}.");

            listHost = new UIElement();
            listHost.Left.Set(20, 0);
            listHost.Top.Set(84, 0);
            listHost.Width.Set(370, 0);
            listHost.Height.Set(ArmorStats.MaxPerList * 36, 0);
            content.Append(listHost);

            AddText(content, "Hover an effect to see what it does. Abilities like", 20, 310, 0.75f);
            AddText(content, "double jumps are on or off, so they have no amount.", 20, 328, 0.75f);
            AddText(content, "To change one, remove it (X) and add another.", 20, 346, 0.75f);
            AddText(content, "Two dashes don't stack: the first one worn wins.", 20, 370, 0.75f);

            Hints.Attach(UIHelpers.MakeButton(content, "Save", 20, 440, 200, Save),
                "Saves the accessory. Worn copies update straight away.");

            // --- right: start from vanilla, and a preview ---
            AddText(content, "Works like (any accessory)", 420, 6, 0.9f);
            vanillaPicker = new SearchPicker(content, 420, 34, 370, "click or type, e.g. boots, bottle, shield...", 420, 370, false,
                SearchAccessories, e => PickCopy(e.Type),
                (sb, e, c, size) => IconDraw.Item(sb, e.Type, c, size));
            vanillaPicker.List.MaxRows = 12;
            Hints.Attach(vanillaPicker.Box, "Makes your accessory work exactly like a real one: every Terraria accessory, plus those from the mods you have turned on (wings too).\nClick and scroll to browse, or type a name or what it does, e.g. \"wings\", \"dash\", \"lava\" or a mod's name.\nThe effects on the left are added on top.");
            loadedText = AddText(content, "", 420, 70, 0.75f);
            Hints.Attach(UIHelpers.MakeButton(content, "Clear", 730, 64, 60, () => { copyId = 0; copyKey = ""; ShowCopy(); SetStatus("No longer copies an accessory. Press Save to keep this."); }),
                "Stop copying the accessory, so only the effects on the left are used.");

            AddText(content, "Tooltip preview", 420, 86, 0.9f);
            previewHost = new UIElement();
            previewHost.Left.Set(420, 0);
            previewHost.Top.Set(114, 0);
            previewHost.Width.Set(370, 0);
            previewHost.Height.Set(300, 0);
            content.Append(previewHost);

            // Dropdowns last, so they draw over everything they open across.
            content.Append(effectPicker.List);
            content.Append(vanillaPicker.List);
        }

        static void BuildAll()
        {
            if (all != null && all.Count > 0) return;
            all = new List<(int, string, string, string, string)>();
            if (ContentSamples.ItemsByType == null) return;
            foreach (var (type, item) in ContentSamples.ItemsByType)
            {
                if (type <= 0 || item == null || !item.accessory || item.ModItem is DataItem) continue;
                string name = Lang.GetItemNameValue(type);
                if (string.IsNullOrWhiteSpace(name)) continue;
                string source = item.ModItem?.Mod.Name ?? "Vanilla";
                List<string> tip = AccessoryCopy.TooltipOf(item);
                string detail = tip.Count > 0 ? tip[0] : "";
                string modName = item.ModItem?.Mod.DisplayName ?? "";
                string search = (name + " " + modName + " " + source + " " + string.Join(" ", tip) + (item.wingSlot > 0 ? " wings fly" : "")).ToLowerInvariant();
                all.Add((type, name, source, detail, search));
            }
            // Vanilla first, then each mod, alphabetical inside each.
            all = all.OrderBy(x => x.Source == "Vanilla" ? 0 : 1).ThenBy(x => x.Source).ThenBy(x => x.Name).ToList();
        }

        static List<BossEntry> SearchAccessories(string query)
        {
            BuildAll();
            var list = new List<BossEntry>();
            string q = (query ?? "").Trim().ToLowerInvariant();
            // Names that match come before matches found only in the tooltip.
            var hits = all.Where(x => SearchPicker.Matches(q, x.Search))
                .OrderBy(x => q.Length > 0 && x.Name.ToLowerInvariant().Contains(q) ? 0 : 1);
            foreach (var x in hits)
            {
                list.Add(new BossEntry { Type = x.Type, Name = x.Name, Source = x.Source, Detail = x.Detail });
                if (list.Count >= 300) break;
            }
            return list;
        }

        void PickCopy(int type)
        {
            if (type <= 0 || !ContentSamples.ItemsByType.TryGetValue(type, out Item item) || item == null) return;
            if (item.ModItem != null)
            {
                copyId = 0;
                copyKey = item.ModItem.Mod.Name + "/" + item.ModItem.Name;
            }
            else
            {
                copyId = type;
                copyKey = "";
            }
            ShowCopy();
            SetStatus($"Works like {Lang.GetItemNameValue(type)}. Add extra effects if you like, then press Save.");
        }

        ArmorDef PendingCopy => new ArmorDef { CopyItemId = copyId, CopyItemKey = copyKey };

        void ShowCopy()
        {
            string name = AccessoryCopy.NameOf(PendingCopy);
            loadedText.SetText(name.Length == 0 ? "Not copying anything." : name.StartsWith("Missing") ? name + " (mod off)" : "Works like: " + name);
            lastPreview = "";
        }

        static UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            parent.Append(t);
            return t;
        }

        // ---------- effect rows ----------

        void SyncAmounts()
        {
            for (int i = 0; i < bonuses.Count && i < boxes.Count; i++)
                if (float.TryParse(boxes[i].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    bonuses[i].Amount = Math.Clamp(v, -1000f, 1000f);
        }

        void AddEffect(int stat)
        {
            SyncAmounts();
            if (bonuses.Count >= ArmorStats.MaxPerList)
            {
                SetStatus($"Up to {ArmorStats.MaxPerList} effects.");
                return;
            }
            bonuses.Add(new StatBonus { Stat = Math.Clamp(stat, 0, ArmorStats.Count - 1), Amount = ArmorStats.IsSwitch(stat) ? 1f : 10f });
            RebuildRows();
        }

        void RebuildRows()
        {
            listHost.RemoveAllChildren();
            boxes.Clear();
            if (bonuses.Count == 0)
            {
                AddText(listHost, "None yet. Search above to add one (optional).", 0, 6, 0.8f);
                return;
            }

            for (int i = 0; i < bonuses.Count; i++)
            {
                StatBonus b = bonuses[i];
                float y = i * 36;
                var label = new UITextPanel<string>(ArmorStats.Names[Math.Clamp(b.Stat, 0, ArmorStats.Count - 1)], 0.85f);
                label.Left.Set(0, 0);
                label.Top.Set(y, 0);
                label.Width.Set(220, 0);
                label.Height.Set(30, 0);
                label.PaddingTop = 6;
                listHost.Append(label);
                Hints.Attach(label, ArmorStats.Describe(new StatBonus { Stat = b.Stat, Amount = ArmorStats.IsSwitch(b.Stat) ? 0f : 10f })
                    + (ArmorStats.IsSwitch(b.Stat) ? "\n(On or off, so it has no amount.)" : "\n(Shown with an amount of 10; type your own on the right.)"));

                var amount = new UIInput(ArmorStats.IsSwitch(b.Stat) ? "-" : "0", true, true, 7) { AllowNegative = true };
                amount.Left.Set(226, 0);
                amount.Top.Set(y, 0);
                amount.Width.Set(70, 0);
                amount.Height.Set(30, 0);
                amount.Text = ArmorStats.IsSwitch(b.Stat) ? "" : b.Amount.ToString("0.##", CultureInfo.InvariantCulture);
                listHost.Append(amount);
                boxes.Add(amount);

                UIHelpers.MakeButton(listHost, "X", 302, y, 30, () => { SyncAmounts(); bonuses.Remove(b); RebuildRows(); });
            }
        }

        /// <summary>What the item's tooltip will say, kept up to date as you edit.</summary>
        void UpdatePreview()
        {
            SyncAmounts();
            var lines = new List<string>();
            Item copied = AccessoryCopy.Sample(PendingCopy);
            int d = int.TryParse(defenseBox.Text, out int typed) ? Math.Max(0, typed) : 0;
            if (copied != null) d += copied.defense;
            if (d > 0)
                lines.Add($"{d} defense");
            lines.Add("Equipable");
            if (copied != null)
            {
                lines.Add("Works like: " + Lang.GetItemNameValue(copied.type));
                lines.AddRange(AccessoryCopy.TooltipOf(copied));
            }
            lines.AddRange(ArmorStats.Lines(bonuses));
            string key = string.Join("|", lines);
            if (key == lastPreview) return;
            lastPreview = key;

            previewHost.RemoveAllChildren();
            for (int i = 0; i < lines.Count; i++)
                AddText(previewHost, lines[i], 0, i * 22, 0.8f);
        }

        void Save()
        {
            var def = Def;
            if (def == null) return;
            SyncAmounts();
            ArmorDef a = def.Armor ?? (def.Armor = new ArmorDef());
            a.Defense = int.TryParse(defenseBox.Text, out int d) ? Math.Clamp(d, 0, 999) : 0;
            a.Bonuses = bonuses.Select(b => b.Clone()).ToList();
            a.CopyItemId = copyId;
            a.CopyItemKey = copyKey;
            ItemStore.Save();
            SetStatus("Saved.");
        }

        void SetStatus(string text) => status?.SetText(text);
    }
}
