using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>Tiles for the visual effect styles. Click one to apply it to the form.</summary>
    public class VfxPresetGrid : UIElement
    {
        public const int Cols = 5;
        public const int Rows = 3;
        public const int PerPage = Cols * Rows;
        const int TileW = 78;
        const int TileH = 64;

        public int Selected = -1;
        public int Page;
        public Action<VfxPreset> OnSelect;

        public static int PageCount => Math.Max(1, (VfxPresets.All.Length + PerPage - 1) / PerPage);

        public VfxPresetGrid()
        {
            Width.Set(Cols * TileW, 0);
            Height.Set(Rows * TileH, 0);
        }

        public void TurnPage(int delta) => Page = ((Page + delta) % PageCount + PageCount) % PageCount;

        int IndexAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.Y < d.Y) return -1;
            int cx = (int)((mouse.X - d.X) / TileW);
            int cy = (int)((mouse.Y - d.Y) / TileH);
            if (cx >= Cols || cy >= Rows) return -1;
            int idx = Page * PerPage + cy * Cols + cx;
            return idx < VfxPresets.All.Length ? idx : -1;
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);
            int i = IndexAt(Main.MouseScreen);
            if (i < 0) return;
            SoundEngine.PlaySound(SoundID.MenuTick);
            Selected = i;
            OnSelect?.Invoke(VfxPresets.All[i]);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            int hover = IndexAt(Main.MouseScreen);

            int first = Page * PerPage;
            int last = Math.Min(VfxPresets.All.Length, first + PerPage);
            for (int i = first; i < last; i++)
            {
                VfxPreset p = VfxPresets.All[i];
                int x = (int)d.X + ((i - first) % Cols) * TileW;
                int y = (int)d.Y + ((i - first) / Cols) * TileH;
                var r = new Rectangle(x + 2, y + 2, TileW - 4, TileH - 4);

                bool selected = i == Selected;
                Color bg = selected ? new Color(120, 100, 40) : i == hover ? new Color(70, 90, 160) : new Color(35, 48, 100);
                spriteBatch.Draw(px, r, bg * 0.95f);
                if (selected)
                    IconDraw.Outline(spriteBatch, r, Color.Gold);

                IconDraw.Item(spriteBatch, AttackPresets.ItemIdByName(p.IconItem), new Vector2(r.Center.X, r.Y + 22), 34f);

                // A small swatch of the style's light colour.
                if (p.Enabled)
                    spriteBatch.Draw(px, new Rectangle(r.X + 6, r.Y + 6, 10, 10), new Color(p.R, p.G, p.B));

                // A small star in the other corner marks styles that flash on hit.
                if (p.Enabled && p.Flash > 0)
                    Utils.DrawBorderString(spriteBatch, "*", new Vector2(r.Right - 9, r.Y + 11), Color.White, 0.8f, 0.5f, 0.5f);

                Vector2 size = Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(p.Name);
                float scale = Math.Min(0.75f, (TileW - 10f) / Math.Max(1f, size.X));
                Utils.DrawBorderString(spriteBatch, p.Name, new Vector2(r.Center.X, r.Bottom - 9), Color.White, scale, 0.5f, 0.5f);
            }

            if (hover >= 0)
                Main.hoverItemName = VfxPresets.All[hover].Name;
        }
    }

    /// <summary>A bar showing the slash arc colours fading from colour 1 to colour 2.</summary>
    public class ArcPreview : UIPanel
    {
        readonly Func<float, Color> colorAt;

        public ArcPreview(Func<float, Color> colorAt)
        {
            this.colorAt = colorAt;
            SetPadding(0);
            BackgroundColor = Color.Black;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            CalculatedStyle d = GetInnerDimensions();
            const int n = 32;
            float w = (d.Width - 8) / n;
            for (int i = 0; i < n; i++)
            {
                var r = new Rectangle((int)(d.X + 4 + i * w), (int)d.Y + 4, (int)Math.Ceiling(w), (int)d.Height - 8);
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, r, colorAt(i / (float)(n - 1)));
            }
        }
    }

    /// <summary>A coloured square showing the light colour, scaled by its strength.</summary>
    public class ColorSwatch : UIPanel
    {
        readonly Func<Color> getColor;

        public ColorSwatch(Func<Color> getColor)
        {
            this.getColor = getColor;
            SetPadding(0);
            BackgroundColor = Color.Black;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            CalculatedStyle d = GetInnerDimensions();
            var r = new Rectangle((int)d.X + 4, (int)d.Y + 4, (int)d.Width - 8, (int)d.Height - 8);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, r, getColor());
        }
    }

    /// <summary>
    /// Edit a weapon's visual effects: dust while swinging, a trail on its projectile, a burst when it hits,
    /// and a coloured light. Vanilla-style looks can be applied as a starting point.
    /// </summary>
    public class VfxState : UIState
    {
        UIPanel root;
        UIElement content;
        UIText subtitle, status, presetInfo, dustLabel;
        VfxPresetGrid grid;
        SuggestionList suggest;

        UIInput dustBox, swingBox, trailBox, hitBox, scaleBox, rBox, gBox, bBox, strengthBox;
        UITextPanel<string> enabledBtn, gravBtn, tintBtn, heldBtn, pageBtn, arcBtn, rainbowBtn, flashBtn, swingBtn, sparkleBtn;
        int swingEffect, hitSparkle;

        // Short names for the buttons (the full names are in VanillaFx).
        static readonly string[] SwingShort = { "None", "Night's Edge", "Excalibur", "True Excal.", "Terra Blade", "Horseman", "Energy" };
        UIInput flashSizeBox;
        UIText gridPageText, arcEditingText;
        ColorSwatch arcSwatch1, arcSwatch2;
        int arcEditing = 1;   // which slash colour the picker edits
        int hitFlash;
        UIElement dustPageEl, arcPageEl, fieldParent;
        UIInput c1r, c1g, c1b, c2r, c2g, c2b, arcLenBox, arcThickBox;
        bool arcOn, rainbow, arcPage;
        int arcStyle = 1;
        UITextPanel<string> styleBtn;
        static string[] StyleNames => VfxArcLayer.StyleNames;
        static string[] FlashNames => VfxFlashLayer.FlashNames;

        bool enabled, noGravity, tint, held;
        int dustId = DustID.Torch;
        string dustText = "";
        string lastSuggestText = "";
        string lastDustLabel;
        int editingSlot = -1;
        bool built;

        public override void OnInitialize() => Build();

        ItemDefinition Def => editingSlot >= 0 && editingSlot < ItemStore.MaxSlots ? ItemStore.Slots[editingSlot] : null;

        public void Open(int slot)
        {
            editingSlot = slot;
            Build();
            LoadForm();
            SetStatus("Pick a style or edit the settings, then press Save effects.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            if (built && suggest != null)
                UpdateSuggestions();

            if (built && dustLabel != null)
            {
                string label = "Dust: " + DustCatalog.NameOf(dustId);
                if (label != lastDustLabel)
                {
                    lastDustLabel = label;
                    dustLabel.SetText(label);
                }
            }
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

            AddText(root, "Visual Effects", 20, 14, 1.2f);
            subtitle = AddText(root, "", 20, 48, 0.85f);
            UIHelpers.MakeButton(root, "Done", 710, 10, 90, () => ModContent.GetInstance<UISystem>().ReturnToCreator());
            status = AddText(root, "", 20, 552, 0.8f);

            content = new UIElement();
            content.Width.Set(820, 0);
            content.Height.Set(480, 0);
            content.Top.Set(80, 0);
            root.Append(content);

            AddSubPanel(content, 410, 0, 390, 470);

            // --- left: styles and light ---
            AddText(content, "Effect style (click one to apply)", 20, 0, 0.9f);

            grid = new VfxPresetGrid();
            grid.Left.Set(20, 0);
            grid.Top.Set(28, 0);
            grid.OnSelect = ApplyPreset;
            content.Append(grid);

            // Page arrows for the style grid.
            UIHelpers.MakeButton(content, "<", 290, -4, 32, () => { grid.TurnPage(-1); UpdateGridPage(); });
            gridPageText = AddText(content, "", 330, 2, 0.8f);
            UIHelpers.MakeButton(content, ">", 368, -4, 32, () => { grid.TurnPage(1); UpdateGridPage(); });

            presetInfo = AddText(content, "", 20, 224, 0.8f);

            AddText(content, "Light colour", 20, 250, 1f);
            rBox = Field("Red", 20, 90, 276, 70, "255", false, 3);
            gBox = Field("Green", 20, 90, 310, 70, "255", false, 3);
            bBox = Field("Blue", 20, 90, 344, 70, "255", false, 3);
            strengthBox = Field("Strength %", 20, 120, 378, 70, "100", false, 3);

            // Drag in the square / strip to pick the light colour; the boxes on the left follow along.
            var lightPicker = new ColorPicker(LightColorRaw, c => SetBoxes(rBox, gBox, bBox, c), 128);
            lightPicker.Left.Set(196, 0);
            lightPicker.Top.Set(278, 0);
            content.Append(lightPicker);

            var swatch = new ColorSwatch(CurrentLightColor);
            swatch.Left.Set(356, 0);
            swatch.Top.Set(276, 0);
            swatch.Width.Set(40, 0);
            swatch.Height.Set(132, 0);
            content.Append(swatch);

            Hints.Attach(UIHelpers.MakeButton(content, "Save effects", 20, 424, 200, Save), "Saves the effects. They work in game straight away.");
            Hints.Attach(UIHelpers.MakeButton(content, "Reset", 230, 424, 110, () => { LoadForm(); SetStatus("Reloaded the saved settings."); }), "Throws away unsaved changes and goes back to the last saved settings.");

            // --- right: two pages (dust and light / slash arc) ---
            enabledBtn = UIHelpers.MakeButton(content, "Effects: Off", 420, 8, 180, () => { enabled = !enabled; UpdateToggleTexts(); });
            pageBtn = UIHelpers.MakeButton(content, "Page: Dust", 610, 8, 180, () => { arcPage = !arcPage; ShowPage(); });

            dustPageEl = NewPage();
            arcPageEl = NewPage();

            fieldParent = dustPageEl;
            dustBox = Field("Dust", 420, 480, 50, 310, "type a dust name...", false, 40);
            dustLabel = AddText(dustPageEl, "", 420, 86, 0.75f);

            swingBox = Field("Swing", 420, 500, 122, 80, "4", false, 2);
            trailBox = Field("Shot trail", 596, 690, 122, 90, "3", false, 2);
            hitBox = Field("Hit burst", 420, 500, 158, 80, "8", false, 2);
            scaleBox = Field("Dust size", 596, 690, 158, 90, "1", true, 4);

            gravBtn = PageButton(dustPageEl, "Floaty: On", 420, 202, 180, () => { noGravity = !noGravity; UpdateToggleTexts(); });
            tintBtn = PageButton(dustPageEl, "Colour dust: Off", 610, 202, 180, () => { tint = !tint; UpdateToggleTexts(); });
            heldBtn = PageButton(dustPageEl, "Glow held: Off", 420, 238, 180, () => { held = !held; UpdateToggleTexts(); });
            flashBtn = PageButton(dustPageEl, "Hit flash: None", 610, 238, 180, () => { hitFlash = (hitFlash + 1) % FlashNames.Length; UpdateToggleTexts(); });
            flashBtn.OnRightClick += (_, _) => { hitFlash = (hitFlash + FlashNames.Length - 1) % FlashNames.Length; UpdateToggleTexts(); };
            flashSizeBox = Field("Flash size %", 610, 710, 274, 80, "100", false, 3);
            sparkleBtn = PageButton(dustPageEl, "Sparkle: None", 420, 274, 180, () => { hitSparkle = (hitSparkle + 1) % VanillaFx.Sparkles.Length; UpdateToggleTexts(); });
            sparkleBtn.OnRightClick += (_, _) => { hitSparkle = (hitSparkle + VanillaFx.Sparkles.Length - 1) % VanillaFx.Sparkles.Length; UpdateToggleTexts(); };

            AddText(dustPageEl, "Swing / Shot trail / Hit burst: how much dust", 420, 314, 0.75f);
            AddText(dustPageEl, "appears (0 = none, 10 = lots).", 420, 332, 0.75f);
            AddText(dustPageEl, "Floaty: dust drifts instead of falling.", 420, 352, 0.75f);
            AddText(dustPageEl, "Colour dust: tint the dust with the light colour.", 420, 370, 0.75f);
            AddText(dustPageEl, "Glow held: the light shines while you hold it.", 420, 388, 0.75f);
            AddText(dustPageEl, "Hit flash: light where a hit lands, in the light colour.", 420, 406, 0.75f);
            AddText(dustPageEl, "Shot trail only shows if the sword fires a projectile.", 420, 430, 0.75f);

            // Slash arc page.
            fieldParent = arcPageEl;
            arcBtn = PageButton(arcPageEl, "Slash arc: Off", 420, 50, 180, () => { arcOn = !arcOn; UpdateToggleTexts(); });
            swingBtn = PageButton(arcPageEl, "Swing: None", 610, 50, 180, () => { swingEffect = (swingEffect + 1) % VanillaFx.SwingNames.Length; UpdateToggleTexts(); });
            swingBtn.OnRightClick += (_, _) => { swingEffect = (swingEffect + VanillaFx.SwingNames.Length - 1) % VanillaFx.SwingNames.Length; UpdateToggleTexts(); };
            c1r = Field("Colour 1", 420, 520, 96, 60, "255", false, 3);
            c1g = Field("", 420, 586, 96, 60, "255", false, 3);
            c1b = Field("", 420, 652, 96, 60, "255", false, 3);
            c2r = Field("Colour 2", 420, 520, 132, 60, "120", false, 3);
            c2g = Field("", 420, 586, 132, 60, "120", false, 3);
            c2b = Field("", 420, 652, 132, 60, "255", false, 3);

            // Swatches for the two colours: click one to edit it with the picker below.
            arcSwatch1 = ArcSwatch(() => BoxColor(c1r, c1g, c1b, 255, 255, 255), 96, 1);
            arcSwatch2 = ArcSwatch(() => BoxColor(c2r, c2g, c2b, 120, 120, 255), 132, 2);
            rainbowBtn = PageButton(arcPageEl, "Rainbow: Off", 420, 174, 180, () => { rainbow = !rainbow; UpdateToggleTexts(); });
            styleBtn = PageButton(arcPageEl, "Style: Wispy", 610, 174, 180, () => { arcStyle = (arcStyle + 1) % StyleNames.Length; UpdateToggleTexts(); });
            styleBtn.OnRightClick += (_, _) => { arcStyle = (arcStyle + StyleNames.Length - 1) % StyleNames.Length; UpdateToggleTexts(); };
            arcLenBox = Field("Length", 420, 500, 214, 80, "14", false, 2);
            arcThickBox = Field("Thickness %", 596, 700, 214, 80, "45", false, 3);

            var gradient = new ArcPreview(ArcColorAt);
            gradient.Left.Set(420 - PageX, 0);
            gradient.Top.Set(256, 0);
            gradient.Width.Set(370, 0);
            gradient.Height.Set(28, 0);
            arcPageEl.Append(gradient);

            var arcPicker = new ColorPicker(EditedArcColor, SetEditedArcColor, 108);
            arcPicker.Left.Set(420 - PageX, 0);
            arcPicker.Top.Set(296, 0);
            arcPageEl.Append(arcPicker);

            arcEditingText = AddText(arcPageEl, "", 562, 298, 0.8f);
            AddText(arcPageEl, "Click a swatch above", 562, 324, 0.75f);
            AddText(arcPageEl, "to choose which one.", 562, 342, 0.75f);
            AddText(arcPageEl, "1 = bright edge,", 562, 366, 0.75f);
            AddText(arcPageEl, "2 = where it fades.", 562, 384, 0.75f);
            AddText(arcPageEl, "Length: how long it lingers. Thickness: how far in", 420, 416, 0.75f);
            AddText(arcPageEl, "it reaches. Rainbow ignores both colours.", 420, 434, 0.75f);

            fieldParent = content;
            content.Append(dustPageEl);

            // Added last so the dropdown draws over the fields beneath it.
            suggest = new SuggestionList();
            suggest.Left.Set(480, 0);
            suggest.DrawIcon = (sb, e, c, s) => Utils.DrawBorderString(sb, "*", c, Color.White, 0.9f, 0.5f, 0.5f);
            suggest.OnPick = PickDust;
            content.Append(suggest);
            AddHints();
        }

        /// <summary>Hover help for every field and button on this page.</summary>
        void AddHints()
        {
            string rgb = "The colour of the light the sword gives off. Drag in the colour picker, or type each of red, green and blue from 0 to 255.";
            Hints.Attach(rBox, rgb);
            Hints.Attach(gBox, rgb);
            Hints.Attach(bBox, rgb);
            Hints.Attach(strengthBox, "How bright the light is. 100 = about as bright as a torch, 0 = no light at all.");
            Hints.Attach(enabledBtn, "Turns all of this item's visual effects on or off.");
            Hints.Attach(pageBtn, "Switches between the Dust settings (particles) and the Slash arc settings (the glowing swing).");
            Hints.Attach(dustBox, "The particles the sword gives off. Type a word like \"fire\", \"ice\" or \"gold\" and pick from the list.");
            Hints.Attach(swingBox, "How many particles appear while you swing. 0 = none, 10 = lots.");
            Hints.Attach(trailBox, "How many particles trail behind the sword's projectile (if it has one). 0 = none, 10 = lots.");
            Hints.Attach(hitBox, "How many particles burst out when you hit an enemy. 0 = none, 10 = lots.");
            Hints.Attach(scaleBox, "How big each particle is. 1 = normal, 2 = twice as big.");
            Hints.Attach(gravBtn, "On: particles float and drift. Off: they fall to the ground.");
            Hints.Attach(tintBtn, "On: particles take on the light colour above.");
            Hints.Attach(heldBtn, "On: the sword glows even when you're just holding it, not only while swinging.");
            Hints.Attach(flashBtn, "A burst of light where a hit lands: a star, a burst, a ring and more. Click for the next, right-click for the previous.");
            Hints.Attach(flashSizeBox, "How big the hit flash is. 100 = normal, 200 = twice as big.");
            Hints.Attach(arcBtn, "Turns the glowing crescent that follows the blade as you swing on or off.");
            Hints.Attach(swingBtn, "A big vanilla swing effect drawn with every swing: the real Night's Edge, Excalibur, True Excalibur, Terra Blade or Horseman's Blade arc.\nEnergy: the same Excalibur-style arc in your Colour 1 and 2 (or rainbow).\nIt's only a visual; your sword still does the damage. Right-click to go back.");
            Hints.Attach(sparkleBtn, "A vanilla burst of sparkles where a hit lands, like Excalibur's or the Terra Blade's. Right-click to go back.");
            Hints.Attach(c1r, "Colour 1 is the bright leading edge of the slash. Click its swatch to edit it with the picker.");
            Hints.Attach(c2r, "Colour 2 is where the slash fades out. Click its swatch to edit it with the picker.");
            Hints.Attach(rainbowBtn, "Cycles through every colour, ignoring Colour 1 and 2.");
            Hints.Attach(styleBtn, "The texture of the slash: smooth, smoky, streaked, fiery, electric and more. Click for the next, right-click for the previous.");
            Hints.Attach(arcLenBox, "How long the slash lingers behind the blade. 4 = a short flick, 30 = a long sweeping trail.");
            Hints.Attach(arcThickBox, "How far the slash reaches in from the sword's tip towards you. 10 = a thin line at the tip, 100 = the whole blade.");
        }

        UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(IsPage(parent) ? x - PageX : x, 0);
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

        // Pages cover only the right-hand panel; anything bigger would block clicks on the controls under it.
        const float PageX = 410f;

        bool IsPage(UIElement e) => e != null && (e == dustPageEl || e == arcPageEl);

        UITextPanel<string> PageButton(UIElement parent, string text, float x, float y, float w, Action onClick) =>
            UIHelpers.MakeButton(parent, text, x - PageX, y, w, onClick);

        UIElement NewPage()
        {
            var el = new UIElement();
            el.Left.Set(PageX, 0);
            el.Width.Set(390, 0);
            el.Height.Set(470, 0);
            return el;
        }

        void ShowPage()
        {
            HideSuggestions();
            content.RemoveChild(dustPageEl);
            content.RemoveChild(arcPageEl);
            content.RemoveChild(suggest);
            content.Append(arcPage ? arcPageEl : dustPageEl);
            content.Append(suggest);   // keep the dropdown on top
            UpdateToggleTexts();
        }

        Color ArcColorAt(float t)
        {
            if (rainbow)
                return Main.hslToRgb(t, 1f, 0.6f);
            var a = new Color(ParseInt(c1r, 255, 0, 255), ParseInt(c1g, 255, 0, 255), ParseInt(c1b, 255, 0, 255));
            var b = new Color(ParseInt(c2r, 120, 0, 255), ParseInt(c2g, 120, 0, 255), ParseInt(c2b, 255, 0, 255));
            return Color.Lerp(a, b, t);
        }

        UIInput Field(string label, float labelX, float boxX, float y, float boxWidth, string placeholder, bool decimals, int maxLength)
        {
            UIElement parent = fieldParent ?? content;
            UIText labelText = label.Length > 0 ? AddText(parent, label, labelX, y + 6, 0.8f) : null;
            var box = new UIInput(placeholder, label != "Dust", decimals, maxLength);
            Hints.RegisterLabel(box, labelText);
            box.Left.Set(IsPage(parent) ? boxX - PageX : boxX, 0);
            box.Top.Set(y, 0);
            box.Width.Set(boxWidth, 0);
            box.Height.Set(30, 0);
            parent.Append(box);
            return box;
        }

        void UpdateToggleTexts()
        {
            UIHelpers.SetButtonText(enabledBtn, "Effects: " + (enabled ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(pageBtn, "Page: " + (arcPage ? "Slash arc" : "Dust"), 180);
            UIHelpers.SetButtonText(arcBtn, "Slash arc: " + (arcOn ? "On" : "Off"), 370);
            UIHelpers.SetButtonText(rainbowBtn, "Rainbow: " + (rainbow ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(styleBtn, "Style: " + StyleNames[Math.Clamp(arcStyle, 0, StyleNames.Length - 1)], 180);
            arcBtn.BorderColor = arcOn ? Color.LimeGreen : Color.Black;
            if (arcSwatch1 != null)
            {
                arcSwatch1.BorderColor = arcEditing == 1 ? Color.Gold : Color.Black;
                arcSwatch2.BorderColor = arcEditing == 2 ? Color.Gold : Color.Black;
                arcEditingText?.SetText("Editing: Colour " + arcEditing);
            }
            rainbowBtn.BorderColor = rainbow ? Color.LimeGreen : Color.Black;
            UIHelpers.SetButtonText(gravBtn, "Floaty: " + (noGravity ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(tintBtn, "Colour dust: " + (tint ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(heldBtn, "Glow held: " + (held ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(flashBtn, "Hit flash: " + FlashNames[Math.Clamp(hitFlash, 0, FlashNames.Length - 1)], 180);
            flashBtn.BorderColor = hitFlash > 0 ? Color.LimeGreen : Color.Black;
            if (swingBtn != null)
            {
                UIHelpers.SetButtonText(swingBtn, "Swing: " + SwingShort[Math.Clamp(swingEffect, 0, SwingShort.Length - 1)], 180);
                swingBtn.BorderColor = swingEffect > 0 ? Color.LimeGreen : Color.Black;
                string sp = VanillaFx.Sparkles[Math.Clamp(hitSparkle, 0, VanillaFx.Sparkles.Length - 1)].Label;
                if (sp.Length > 13) sp = sp.Substring(0, 12) + ".";
                UIHelpers.SetButtonText(sparkleBtn, "Sparkle: " + sp, 180);
                sparkleBtn.BorderColor = hitSparkle > 0 ? Color.LimeGreen : Color.Black;
            }

            enabledBtn.BorderColor = enabled ? Color.LimeGreen : Color.Black;
            gravBtn.BorderColor = noGravity ? Color.LimeGreen : Color.Black;
            tintBtn.BorderColor = tint ? Color.LimeGreen : Color.Black;
            heldBtn.BorderColor = held ? Color.LimeGreen : Color.Black;
        }

        void UpdateGridPage() => gridPageText?.SetText($"{grid.Page + 1}/{VfxPresetGrid.PageCount}");

        // ---------- colour picker helpers ----------

        static Color BoxColor(UIInput r, UIInput g, UIInput b, int fr, int fg, int fb) =>
            new Color(ParseInt(r, fr, 0, 255), ParseInt(g, fg, 0, 255), ParseInt(b, fb, 0, 255));

        static void SetBoxes(UIInput r, UIInput g, UIInput b, Color c)
        {
            r.Text = c.R.ToString();
            g.Text = c.G.ToString();
            b.Text = c.B.ToString();
        }

        Color LightColorRaw() => BoxColor(rBox, gBox, bBox, 255, 255, 255);

        Color EditedArcColor() => arcEditing == 1 ? BoxColor(c1r, c1g, c1b, 255, 255, 255) : BoxColor(c2r, c2g, c2b, 120, 120, 255);

        void SetEditedArcColor(Color c)
        {
            if (arcEditing == 1) SetBoxes(c1r, c1g, c1b, c);
            else SetBoxes(c2r, c2g, c2b, c);
        }

        ColorSwatch ArcSwatch(Func<Color> color, float y, int which)
        {
            var sw = new ColorSwatch(color);
            sw.Left.Set(720 - PageX, 0);
            sw.Top.Set(y, 0);
            sw.Width.Set(70, 0);
            sw.Height.Set(30, 0);
            sw.OnLeftClick += (_, _) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                arcEditing = which;
                UpdateToggleTexts();
            };
            arcPageEl.Append(sw);
            return sw;
        }

        Color CurrentLightColor()
        {
            float s = Math.Clamp(ParseInt(strengthBox, 100, 0, 300) / 100f, 0f, 1f);
            return new Color((int)(ParseInt(rBox, 255, 0, 255) * s), (int)(ParseInt(gBox, 255, 0, 255) * s), (int)(ParseInt(bBox, 255, 0, 255) * s));
        }

        // ---------- dust dropdown ----------

        void SetDust(int id)
        {
            dustId = Math.Clamp(id, 0, DustID.Count - 1);
            dustText = DustCatalog.NameOf(dustId);
            dustBox.Text = dustText;
            lastSuggestText = dustText;
        }

        void PickDust(BossEntry entry)
        {
            SetDust(entry.Type);
            HideSuggestions();
            SetStatus("Dust set. Press Save effects to keep it.");
        }

        void HideSuggestions()
        {
            if (suggest != null && suggest.Entries.Count > 0)
                suggest.SetEntriesBelow(new List<BossEntry>(), 310, 84);
        }

        void UpdateSuggestions()
        {
            string text = dustBox.Text.Trim();
            bool show = text.Length > 0 && (dustBox.Focused || suggest.IsMouseHovering) && text != dustText;
            if (!show)
            {
                HideSuggestions();
                if (!dustBox.Focused && text != dustText)
                {
                    int exact = DustCatalog.FindExact(text);
                    SetDust(exact >= 0 ? exact : dustId);
                }
                lastSuggestText = "";
                return;
            }

            if (text != lastSuggestText)
            {
                lastSuggestText = text;
                suggest.SetEntriesBelow(DustCatalog.Search(text, 6), 310, 84);
            }
        }

        // ---------- form <-> item ----------

        static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        void LoadForm()
        {
            ItemDefinition def = Def;
            if (def == null) return;

            subtitle.SetText("Editing: " + def.Name);
            VfxDef v = def.Vfx ?? new VfxDef();

            enabled = v.Enabled;
            noGravity = v.NoGravity;
            tint = v.TintDust;
            held = v.HeldGlow;

            SetDust(v.DustId);
            swingBox.Text = v.SwingDensity.ToString();
            trailBox.Text = v.TrailDensity.ToString();
            hitBox.Text = v.HitBurst.ToString();
            scaleBox.Text = F(v.DustScale);
            rBox.Text = v.LightR.ToString();
            gBox.Text = v.LightG.ToString();
            bBox.Text = v.LightB.ToString();
            strengthBox.Text = v.LightStrength.ToString();

            arcOn = v.Arc;
            rainbow = v.ArcRainbow;
            arcStyle = Math.Clamp(v.ArcStyle, 0, StyleNames.Length - 1);
            c1r.Text = v.ArcR1.ToString(); c1g.Text = v.ArcG1.ToString(); c1b.Text = v.ArcB1.ToString();
            c2r.Text = v.ArcR2.ToString(); c2g.Text = v.ArcG2.ToString(); c2b.Text = v.ArcB2.ToString();
            arcLenBox.Text = v.ArcLength.ToString();
            arcThickBox.Text = v.ArcThickness.ToString();
            hitFlash = Math.Clamp(v.HitFlash, 0, FlashNames.Length - 1);
            flashSizeBox.Text = v.HitFlashSize.ToString();
            swingEffect = Math.Clamp(v.SwingEffect, 0, VanillaFx.SwingNames.Length - 1);
            hitSparkle = Math.Clamp(v.HitSparkle, 0, VanillaFx.Sparkles.Length - 1);

            arcPage = false;
            ShowPage();
            grid.Selected = -1;
            UpdateGridPage();
            presetInfo.SetText("Pick a style, then tweak anything on the right.");
            UpdateToggleTexts();
        }

        void ApplyPreset(VfxPreset p)
        {
            presetInfo.SetText(p.Name + ": " + p.Blurb);

            enabled = p.Enabled;
            noGravity = p.NoGravity;
            tint = p.Tint;
            held = p.Held;

            SetDust(VfxPresets.DustIdByName(p.DustName));
            swingBox.Text = p.Swing.ToString();
            trailBox.Text = p.Trail.ToString();
            hitBox.Text = p.Hit.ToString();
            scaleBox.Text = F(p.Scale);
            rBox.Text = p.R.ToString();
            gBox.Text = p.G.ToString();
            bBox.Text = p.B.ToString();
            strengthBox.Text = p.Strength.ToString();

            arcOn = p.Arc;
            rainbow = p.Rainbow;
            arcStyle = Math.Clamp(p.ArcStyle, 0, StyleNames.Length - 1);
            c1r.Text = p.C1[0].ToString(); c1g.Text = p.C1[1].ToString(); c1b.Text = p.C1[2].ToString();
            c2r.Text = p.C2[0].ToString(); c2g.Text = p.C2[1].ToString(); c2b.Text = p.C2[2].ToString();
            arcLenBox.Text = p.ArcLen.ToString();
            arcThickBox.Text = p.ArcThick.ToString();
            hitFlash = Math.Clamp(p.Flash, 0, FlashNames.Length - 1);
            flashSizeBox.Text = p.FlashSize.ToString();
            swingEffect = Math.Clamp(p.SwingFx, 0, VanillaFx.SwingNames.Length - 1);
            hitSparkle = Math.Clamp(p.Sparkle, 0, VanillaFx.Sparkles.Length - 1);

            UpdateToggleTexts();
            SetStatus($"Applied \"{p.Name}\". Press Save effects to keep it.");
        }

        void Save()
        {
            ItemDefinition def = Def;
            if (def == null) return;

            VfxDef v = def.Vfx ?? (def.Vfx = new VfxDef());

            int typed = DustCatalog.FindExact(dustBox.Text);
            if (typed >= 0 && dustBox.Text.Trim() != dustText)
                SetDust(typed);

            v.Enabled = enabled;
            v.NoGravity = noGravity;
            v.TintDust = tint;
            v.HeldGlow = held;
            v.DustId = dustId;
            v.SwingDensity = ParseInt(swingBox, 4, 0, 10);
            v.TrailDensity = ParseInt(trailBox, 3, 0, 10);
            v.HitBurst = ParseInt(hitBox, 8, 0, 30);
            v.DustScale = ParseFloat(scaleBox, 1f, 0.3f, 3f);
            v.LightR = ParseInt(rBox, 255, 0, 255);
            v.LightG = ParseInt(gBox, 255, 0, 255);
            v.LightB = ParseInt(bBox, 255, 0, 255);
            v.LightStrength = ParseInt(strengthBox, 100, 0, 300);

            v.Arc = arcOn;
            v.ArcRainbow = rainbow;
            v.ArcStyle = arcStyle;
            v.ArcR1 = ParseInt(c1r, 255, 0, 255); v.ArcG1 = ParseInt(c1g, 255, 0, 255); v.ArcB1 = ParseInt(c1b, 255, 0, 255);
            v.ArcR2 = ParseInt(c2r, 120, 0, 255); v.ArcG2 = ParseInt(c2g, 120, 0, 255); v.ArcB2 = ParseInt(c2b, 255, 0, 255);
            v.ArcLength = ParseInt(arcLenBox, 14, 4, 30);
            v.ArcThickness = ParseInt(arcThickBox, 45, 10, 100);
            v.HitFlash = Math.Clamp(hitFlash, 0, FlashNames.Length - 1);
            v.HitFlashSize = ParseInt(flashSizeBox, 100, 25, 300);
            v.SwingEffect = Math.Clamp(swingEffect, 0, VanillaFx.SwingNames.Length - 1);
            v.HitSparkle = Math.Clamp(hitSparkle, 0, VanillaFx.Sparkles.Length - 1);

            // The flying slash wave (Attack page) is the most visible part of a slash sword, so give it the same look.
            bool syncedWave = false;
            ProjectileDef shot = def.Projectile;
            if (enabled && arcOn && shot != null && shot.Enabled && shot.Slash)
            {
                shot.SlashStyle = v.ArcStyle;
                shot.SlashRainbow = v.ArcRainbow;
                shot.SlashR1 = v.ArcR1; shot.SlashG1 = v.ArcG1; shot.SlashB1 = v.ArcB1;
                shot.SlashR2 = v.ArcR2; shot.SlashG2 = v.ArcG2; shot.SlashB2 = v.ArcB2;
                syncedWave = true;
            }

            ItemStore.Save();
            SetStatus(syncedWave
                ? $"Saved the effects for \"{def.Name}\" (its slash wave now matches)."
                : $"Saved the effects for \"{def.Name}\".");
        }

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
