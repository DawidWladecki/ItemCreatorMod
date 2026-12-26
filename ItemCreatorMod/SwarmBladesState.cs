using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.Utilities.FileBrowser;

namespace ItemCreatorMod
{
    /// <summary>Draws one swarm blade's sprite, shrunk to fit.</summary>
    public static class BladeDraw
    {
        public static void Draw(SpriteBatch sb, SwarmBlade blade, Vector2 center, float maxSize)
        {
            Texture2D tex = SwarmSwords.BladeTexture(blade, out Rectangle frame, out _);
            if (tex == null) return;
            float scale = Math.Min(2f, maxSize / Math.Max(1, Math.Max(frame.Width, frame.Height)));
            sb.Draw(tex, center, frame, Color.White, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
        }

        /// <summary>A created item's sprite: its custom PNG if it has one, else the vanilla sprite it borrows.</summary>
        public static void DrawOwnItem(SpriteBatch sb, ItemDefinition def, Vector2 center, float maxSize)
        {
            if (def == null) return;
            Draw(sb, BladeFromItem(def), center, maxSize);
        }

        public static SwarmBlade BladeFromItem(ItemDefinition def) => new SwarmBlade
        {
            ItemId = Math.Clamp(def.TextureItemId, 1, ItemID.Count - 1),
            CustomSpritePath = def.CustomSpritePath ?? "",
            Label = def.Name,
            Angle = 45f,
        };
    }

    /// <summary>The swords currently in the swarm. Click one to select it.</summary>
    public class BladeListGrid : UIElement
    {
        public const int Cols = 8;
        public const int Rows = 2;
        public const int Cell = 46;

        readonly Func<List<SwarmBlade>> getList;
        public int Selected = -1;
        public Action<int> OnSelect;

        public BladeListGrid(Func<List<SwarmBlade>> getList)
        {
            this.getList = getList;
            Width.Set(Cols * Cell, 0);
            Height.Set(Rows * Cell, 0);
        }

        int IndexAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.Y < d.Y) return -1;
            int cx = (int)((mouse.X - d.X) / Cell), cy = (int)((mouse.Y - d.Y) / Cell);
            if (cx >= Cols || cy >= Rows) return -1;
            int i = cy * Cols + cx;
            return i < getList().Count ? i : -1;
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);
            int i = IndexAt(Main.MouseScreen);
            if (i < 0) return;
            SoundEngine.PlaySound(SoundID.MenuTick);
            Selected = i;
            OnSelect?.Invoke(i);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            List<SwarmBlade> list = getList();
            int hover = IndexAt(Main.MouseScreen);

            for (int i = 0; i < Cols * Rows; i++)
            {
                var r = new Rectangle((int)d.X + (i % Cols) * Cell + 2, (int)d.Y + (i / Cols) * Cell + 2, Cell - 4, Cell - 4);
                bool filled = i < list.Count;
                Color bg = !filled ? new Color(25, 32, 70) : i == Selected ? new Color(120, 100, 40) : i == hover ? new Color(70, 90, 160) : new Color(35, 48, 100);
                spriteBatch.Draw(px, r, bg * 0.95f);
                if (!filled) continue;
                if (i == Selected) IconDraw.Outline(spriteBatch, r, Color.Gold);
                BladeDraw.Draw(spriteBatch, list[i], r.Center.ToVector2(), 36f);
            }

            if (hover >= 0)
                Main.hoverItemName = string.IsNullOrWhiteSpace(list[hover].Label) ? "Sword" : list[hover].Label;
        }
    }

    /// <summary>The player's own created items. Click one to add its sprite to the swarm.</summary>
    public class OwnItemGrid : UIElement
    {
        public const int Cols = 8;
        public const int Rows = 3;
        public const int Cell = 46;
        const int PerPage = Cols * Rows;

        public readonly List<int> Slots = new List<int>();
        public int Page;
        public Action<int> OnPick;

        public int PageCount => Math.Max(1, (Slots.Count + PerPage - 1) / PerPage);

        public OwnItemGrid()
        {
            Width.Set(Cols * Cell, 0);
            Height.Set(Rows * Cell, 0);
        }

        public void Refresh()
        {
            Slots.Clear();
            for (int i = 0; i < ItemStore.MaxSlots; i++)
                if (ItemStore.Slots[i] != null)
                    Slots.Add(i);
            Page = Math.Clamp(Page, 0, PageCount - 1);
        }

        public void TurnPage(int delta) => Page = ((Page + delta) % PageCount + PageCount) % PageCount;

        int IndexAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.Y < d.Y) return -1;
            int cx = (int)((mouse.X - d.X) / Cell), cy = (int)((mouse.Y - d.Y) / Cell);
            if (cx >= Cols || cy >= Rows) return -1;
            int i = Page * PerPage + cy * Cols + cx;
            return i < Slots.Count ? i : -1;
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);
            int i = IndexAt(Main.MouseScreen);
            if (i < 0) return;
            SoundEngine.PlaySound(SoundID.MenuTick);
            OnPick?.Invoke(Slots[i]);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            int hover = IndexAt(Main.MouseScreen);

            for (int k = 0; k < PerPage; k++)
            {
                int i = Page * PerPage + k;
                var r = new Rectangle((int)d.X + (k % Cols) * Cell + 2, (int)d.Y + (k / Cols) * Cell + 2, Cell - 4, Cell - 4);
                bool filled = i < Slots.Count;
                spriteBatch.Draw(px, r, (!filled ? new Color(25, 32, 70) : i == hover ? new Color(70, 90, 160) : new Color(35, 48, 100)) * 0.95f);
                if (filled)
                    BladeDraw.DrawOwnItem(spriteBatch, ItemStore.Slots[Slots[i]], r.Center.ToVector2(), 36f);
            }

            if (Slots.Count == 0)
                Utils.DrawBorderString(spriteBatch, "You haven't made any items yet.", new Vector2(d.X + 8, d.Y + 8), Color.Gray, 0.8f);

            if (hover >= 0)
                Main.hoverItemName = ItemStore.Slots[Slots[hover]]?.Name ?? "";
        }
    }

    /// <summary>
    /// Choose the swords a Zenith-style swarm throws: vanilla items, your own created items, or any PNG
    /// (including ones painted here). Changes are saved straight away.
    /// </summary>
    public class SwarmBladesState : UIState
    {
        public const int MaxBlades = BladeListGrid.Cols * BladeListGrid.Rows;

        UIPanel root;
        UIElement content;
        UIText subtitle, status, selectedText, ownPageText;
        BladeListGrid listGrid;
        OwnItemGrid ownGrid;
        SuggestionList suggest;
        UIInput searchBox, pathBox, angleBox;
        SpritePainter painter;

        int editingSlot = -1;
        bool built;
        string lastSuggestText = "";

        static readonly List<SwarmBlade> Empty = new List<SwarmBlade>();

        ItemDefinition Def => editingSlot >= 0 && editingSlot < ItemStore.MaxSlots ? ItemStore.Slots[editingSlot] : null;

        List<SwarmBlade> Blades
        {
            get
            {
                ItemDefinition def = Def;
                if (def == null) return Empty;
                ProjectileDef p = def.Projectile ?? (def.Projectile = new ProjectileDef());
                return p.SwarmBlades ?? (p.SwarmBlades = new List<SwarmBlade>());
            }
        }

        public override void OnInitialize() => Build();

        public void Open(int slot)
        {
            editingSlot = slot;
            Build();
            ClosePainter();
            subtitle.SetText("Editing: " + (Def?.Name ?? ""));
            ownGrid.Refresh();
            UpdateOwnPage();
            Select(Blades.Count > 0 ? 0 : -1);
            SetStatus(Blades.Count == 0
                ? "No swords chosen yet, so the swarm uses the default mix. Add some below."
                : "Click a sword to select it, or add more on the right.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;
            if (built)
                UpdateSuggestions();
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

            AddText(root, "Zenith swords", 20, 14, 1.2f);
            subtitle = AddText(root, "", 20, 48, 0.85f);
            UIHelpers.MakeButton(root, "Done", 710, 10, 90, () => ModContent.GetInstance<UISystem>().ReturnToAttack());
            status = AddText(root, "", 20, 552, 0.8f);

            content = new UIElement();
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

            // --- left: the swords in the swarm ---
            AddText(content, $"Swords in the swarm (up to {MaxBlades})", 20, 0, 0.9f);
            listGrid = new BladeListGrid(() => Blades);
            listGrid.Left.Set(20, 0);
            listGrid.Top.Set(28, 0);
            listGrid.OnSelect = Select;
            content.Append(listGrid);

            selectedText = AddText(content, "", 20, 132, 0.85f);

            AddText(content, "Angle", 20, 166, 0.8f);
            angleBox = new UIInput("45", true, true, 5);
            angleBox.Left.Set(80, 0);
            angleBox.Top.Set(160, 0);
            angleBox.Width.Set(70, 0);
            angleBox.Height.Set(30, 0);
            content.Append(angleBox);
            UIHelpers.MakeButton(content, "Set angle", 160, 160, 110, SetAngle);

            UIHelpers.MakeButton(content, "Remove", 20, 200, 110, Remove);
            UIHelpers.MakeButton(content, "< Move", 136, 200, 110, () => Move(-1));
            UIHelpers.MakeButton(content, "Move >", 252, 200, 110, () => Move(1));
            UIHelpers.MakeButton(content, "Clear all", 20, 236, 110, ClearAll);
            UIHelpers.MakeButton(content, "Add the default mix", 136, 236, 226, AddDefaultMix);

            AddText(content, "Each sword in a volley picks one of these at random.", 20, 284, 0.75f);
            AddText(content, "Add one twice to make it show up more often.", 20, 302, 0.75f);
            AddText(content, "With none chosen, the default mix of vanilla swords", 20, 326, 0.75f);
            AddText(content, "is used (or the attack's Custom PNG, if it has one).", 20, 344, 0.75f);
            AddText(content, "Angle: which way the sprite's tip points. 45 for", 20, 368, 0.75f);
            AddText(content, "swords drawn up-right (vanilla and painted swords),", 20, 386, 0.75f);
            AddText(content, "0 if it points right, 90 if it points straight up.", 20, 404, 0.75f);

            // --- right: ways to add a sword ---
            AddText(content, "Add a vanilla item", 420, 8, 0.9f);
            searchBox = new UIInput("type an item name...", false, false, 40);
            searchBox.Left.Set(420, 0);
            searchBox.Top.Set(32, 0);
            searchBox.Width.Set(370, 0);
            searchBox.Height.Set(30, 0);
            content.Append(searchBox);

            AddText(content, "Add one of your items", 420, 76, 0.9f);
            UIHelpers.MakeButton(content, "<", 680, 72, 32, () => { ownGrid.TurnPage(-1); UpdateOwnPage(); });
            ownPageText = AddText(content, "", 718, 78, 0.8f);
            UIHelpers.MakeButton(content, ">", 758, 72, 32, () => { ownGrid.TurnPage(1); UpdateOwnPage(); });
            ownGrid = new OwnItemGrid();
            ownGrid.Left.Set(420, 0);
            ownGrid.Top.Set(104, 0);
            ownGrid.OnPick = AddOwnItem;
            content.Append(ownGrid);

            AddText(content, "Add a custom PNG", 420, 256, 0.9f);
            pathBox = new UIInput("path to a .png file", false, false, 260);
            pathBox.Left.Set(420, 0);
            pathBox.Top.Set(280, 0);
            pathBox.Width.Set(370, 0);
            pathBox.Height.Set(30, 0);
            content.Append(pathBox);
            UIHelpers.MakeButton(content, "Browse...", 420, 318, 110, Browse);
            UIHelpers.MakeButton(content, "Paint new", 536, 318, 110, OpenPainter);
            UIHelpers.MakeButton(content, "Add", 652, 318, 138, () => AddPng(pathBox.Text.Trim()));
            AddText(content, "A sword you paint is added as soon as you save it.", 420, 360, 0.75f);
            AddText(content, "Your items use their own custom sprite if they have", 420, 384, 0.75f);
            AddText(content, "one, otherwise the vanilla sprite they borrow.", 420, 402, 0.75f);

            // Added last so the dropdown draws over everything beneath it.
            suggest = new SuggestionList();
            suggest.Left.Set(420, 0);
            suggest.DrawIcon = (sb, e, c, s) => IconDraw.Item(sb, e.Type, c, s);
            suggest.OnPick = e => { AddBlade(new SwarmBlade { ItemId = e.Type, Label = e.Name }); searchBox.Text = ""; HideSuggestions(); };
            content.Append(suggest);
        }

        static UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            parent.Append(t);
            return t;
        }

        // ---------- editing the list ----------

        void Commit()
        {
            ItemStore.Save();
        }

        void Select(int i)
        {
            List<SwarmBlade> list = Blades;
            listGrid.Selected = i >= 0 && i < list.Count ? i : -1;
            if (listGrid.Selected < 0)
            {
                selectedText.SetText(list.Count == 0 ? "Using the default mix." : "Nothing selected.");
                angleBox.Text = "";
                return;
            }
            SwarmBlade b = list[listGrid.Selected];
            selectedText.SetText($"Selected: {(string.IsNullOrWhiteSpace(b.Label) ? "Sword" : b.Label)}");
            angleBox.Text = b.Angle.ToString("0.##", CultureInfo.InvariantCulture);
        }

        void AddBlade(SwarmBlade blade)
        {
            List<SwarmBlade> list = Blades;
            if (Def == null) return;
            if (list.Count >= MaxBlades)
            {
                SetStatus($"The swarm can hold up to {MaxBlades} swords. Remove one first.");
                return;
            }
            list.Add(blade);
            Commit();
            Select(list.Count - 1);
            SetStatus($"Added \"{blade.Label}\".");
        }

        void AddOwnItem(int slot)
        {
            ItemDefinition def = ItemStore.Slots[slot];
            if (def == null) return;
            AddBlade(BladeDraw.BladeFromItem(def));
        }

        void AddPng(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                SetStatus("That file doesn't exist. Use Browse... or Paint new.");
                return;
            }
            // Keep our own copy, so the sword survives the original file being moved.
            string stored = ItemStore.StoreSpriteCopy(path);
            AddBlade(new SwarmBlade { CustomSpritePath = stored, Label = Path.GetFileNameWithoutExtension(path), Angle = 45f });
            pathBox.Text = "";
        }

        void Remove()
        {
            List<SwarmBlade> list = Blades;
            int i = listGrid.Selected;
            if (i < 0 || i >= list.Count) { SetStatus("Select a sword to remove."); return; }
            list.RemoveAt(i);
            Commit();
            Select(Math.Min(i, list.Count - 1));
            SetStatus(list.Count == 0 ? "Removed. With no swords left, the default mix is used." : "Removed.");
        }

        void Move(int delta)
        {
            List<SwarmBlade> list = Blades;
            int i = listGrid.Selected, j = i + delta;
            if (i < 0 || i >= list.Count || j < 0 || j >= list.Count) return;
            (list[i], list[j]) = (list[j], list[i]);
            Commit();
            Select(j);
        }

        void ClearAll()
        {
            Blades.Clear();
            Commit();
            Select(-1);
            SetStatus("Cleared. The swarm uses the default mix again.");
        }

        void AddDefaultMix()
        {
            List<SwarmBlade> list = Blades;
            if (Def == null) return;
            int added = 0;
            foreach (SwarmBlade b in SwarmSwords.DefaultBlades())
            {
                if (list.Count >= MaxBlades) break;
                list.Add(b);
                added++;
            }
            Commit();
            Select(list.Count - 1);
            SetStatus(added > 0 ? $"Added {added} vanilla swords; remove any you don't want." : $"The list is full ({MaxBlades}).");
        }

        void SetAngle()
        {
            List<SwarmBlade> list = Blades;
            int i = listGrid.Selected;
            if (i < 0 || i >= list.Count) { SetStatus("Select a sword first."); return; }
            if (!float.TryParse(angleBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float a))
            {
                SetStatus("Type a number of degrees, e.g. 45.");
                return;
            }
            list[i].Angle = ((a % 360f) + 360f) % 360f;
            Commit();
            Select(i);
            SetStatus("Angle set.");
        }

        // ---------- vanilla item search ----------

        void HideSuggestions()
        {
            if (suggest != null && suggest.Entries.Count > 0)
                suggest.SetEntriesBelow(new List<BossEntry>(), 370, 64);
            lastSuggestText = "";
        }

        void UpdateSuggestions()
        {
            string text = searchBox.Text.Trim();
            bool show = text.Length > 0 && (searchBox.Focused || suggest.IsMouseHovering);
            if (!show)
            {
                HideSuggestions();
                return;
            }
            if (text == lastSuggestText) return;
            lastSuggestText = text;

            var entries = new List<BossEntry>();
            foreach (int id in ItemCatalog.Search(text))
            {
                if (entries.Count >= 6) break;
                entries.Add(new BossEntry { Type = id, Name = Lang.GetItemNameValue(id) });
            }
            suggest.SetEntriesBelow(entries, 370, 64);
        }

        void UpdateOwnPage() => ownPageText?.SetText($"{ownGrid.Page + 1}/{ownGrid.PageCount}");

        // ---------- custom PNG ----------

        void Browse()
        {
            if (Main.dedServ) return;
            var dialog = new NativeFileDialog();
            var filters = new[] { new ExtensionFilter("Image Files", "png", "jpg", "jpeg") };
            string path = dialog.OpenFilePanel("Select a sword sprite", filters);
            if (!string.IsNullOrEmpty(path))
                pathBox.Text = path;
        }

        void OpenPainter()
        {
            if (painter == null)
            {
                painter = new SpritePainter(path =>
                {
                    ClosePainter();
                    AddPng(path);
                }, ClosePainter);
            }

            // "Start from: Sprite" loads the sword selected in the list.
            painter.ChosenSprite = () =>
            {
                List<SwarmBlade> list = Blades;
                int i = listGrid.Selected;
                if (i < 0 || i >= list.Count) return (null, Rectangle.Empty);
                Texture2D t = SwarmSwords.BladeTexture(list[i], out Rectangle f, out _);
                return (t, f);
            };
            painter.Open("Sword", pathBox.Text.Trim());
            if (!HasChild(painter))
                Append(painter);
        }

        void ClosePainter()
        {
            if (painter != null && HasChild(painter))
                RemoveChild(painter);
        }

        void SetStatus(string text) => status?.SetText(text);
    }
}
