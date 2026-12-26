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
using Terraria.Utilities.FileBrowser;

namespace ItemCreatorMod
{
    /// <summary>Tiles for the vanilla attack styles. Click one to apply it to the form.</summary>
    public class PresetGrid : UIElement
    {
        public const int Cols = 5;
        public const int Rows = 3;
        const int PerPage = Cols * Rows;
        const int TileW = 78;
        const int TileH = 64;

        public int Selected = -1;
        public int Page;
        public Action<AttackPreset> OnSelect;

        public static int PageCount => Math.Max(1, (AttackPresets.All.Length + PerPage - 1) / PerPage);

        public PresetGrid()
        {
            Width.Set(Cols * TileW, 0);
            Height.Set(Rows * TileH, 0);
        }

        public void TurnPage(int delta) => Page = ((Page + delta) % PageCount + PageCount) % PageCount;

        int IndexAt(Vector2 mouse)
        {
            CalculatedStyle d = GetDimensions();
            if (mouse.X < d.X || mouse.Y < d.Y)
                return -1;

            int cx = (int)((mouse.X - d.X) / TileW);
            int cy = (int)((mouse.Y - d.Y) / TileH);
            if (cx >= Cols || cy >= Rows)
                return -1;

            int idx = Page * PerPage + cy * Cols + cx;
            return idx < AttackPresets.All.Length ? idx : -1;
        }

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);

            int i = IndexAt(Main.MouseScreen);
            if (i < 0)
                return;

            SoundEngine.PlaySound(SoundID.MenuTick);
            Selected = i;
            OnSelect?.Invoke(AttackPresets.All[i]);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            int hover = IndexAt(Main.MouseScreen);

            int first = Page * PerPage;
            int last = Math.Min(AttackPresets.All.Length, first + PerPage);
            for (int i = first; i < last; i++)
            {
                AttackPreset p = AttackPresets.All[i];
                int x = (int)d.X + ((i - first) % Cols) * TileW;
                int y = (int)d.Y + ((i - first) / Cols) * TileH;
                var r = new Rectangle(x + 2, y + 2, TileW - 4, TileH - 4);

                bool selected = i == Selected;
                Color bg = selected ? new Color(120, 100, 40) : i == hover ? new Color(70, 90, 160) : new Color(35, 48, 100);
                spriteBatch.Draw(px, r, bg * 0.95f);
                if (selected)
                    IconDraw.Outline(spriteBatch, r, Color.Gold);

                IconDraw.Item(spriteBatch, AttackPresets.ItemIdByName(p.IconItem), new Vector2(r.Center.X, r.Y + 22), 34f);

                Vector2 size = Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(p.Name);
                float scale = Math.Min(0.75f, (TileW - 10f) / Math.Max(1f, size.X));
                Utils.DrawBorderString(spriteBatch, p.Name, new Vector2(r.Center.X, r.Bottom - 9), Color.White, scale, 0.5f, 0.5f);
            }

            if (hover >= 0)
                Main.hoverItemName = AttackPresets.All[hover].Name;
        }
    }

    /// <summary>Shows the projectile sprite, turned the way it will face when flying to the right.</summary>
    public class ProjectilePreview : UIPanel
    {
        readonly Func<int> getId;
        readonly Func<string> getPath;
        readonly Func<float> getAngle;

        public ProjectilePreview(Func<int> getId, Func<string> getPath, Func<float> getAngle)
        {
            this.getId = getId;
            this.getPath = getPath;
            this.getAngle = getAngle;
            SetPadding(4);
            BackgroundColor = new Color(20, 28, 60) * 0.9f;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);

            var def = new ProjectileDef { SpriteId = getId(), CustomSpritePath = getPath() };
            Texture2D tex = ProjectileSprites.Resolve(def, out Rectangle frame);
            if (tex == null)
                return;

            CalculatedStyle dims = GetInnerDimensions();
            float scale = Math.Min(2f, 52f / Math.Max(frame.Width, frame.Height));
            spriteBatch.Draw(tex, dims.Center(), frame, Color.White, MathHelper.ToRadians(getAngle()),
                frame.Size() / 2f, scale, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Edit how a sword attacks: its reach and swing speed, and an optional projectile with its own
    /// damage, speed, behaviour and sprite. Vanilla attack styles can be applied as a starting point.
    /// </summary>
    public class AttackState : UIState
    {
        UIPanel root;
        UIElement content;
        UIText subtitle, status, presetInfo, spriteName;
        PresetGrid grid;
        UIText gridPageText;
        UITextPanel<string> vanillaBtn;
        bool vanillaAI;
        SpritePainter painter;

        UIInput reachBox, useBox;
        UIInput dmgBox, speedBox, lifeBox, hitsBox, gravBox, bounceBox, countBox, spreadBox, sizeBox, angleBox, spriteBox, customBox, pngMaxBox;
        UITextPanel<string> enabledBtn, homingBtn, skyBtn, wallsBtn, spinBtn, returnBtn;
        bool returns;

        // The look settings (trail, glow, flashes, explosion) being edited; the Look window edits this same object.
        ProjectileLook look = new ProjectileLook();

        bool enabled, homing, sky, walls, spin, swarm, slash, slashRainbow, faceMouse = true;
        UITextPanel<string> faceBtn, swarmBtn, slashBtn, slashRainbowBtn, slashStyleBtn;
        int slashStyle = 1;
        static string[] StyleNames => VfxArcLayer.StyleNames;

        // sound picker
        UIInput soundBox;
        SuggestionList soundSuggest;
        string soundName = SoundCatalog.DefaultName, soundText = SoundCatalog.DefaultName, lastSoundSuggest = "";
        UIElement spriteGroup, slashGroup, fieldParent;
        UIInput s1r, s1g, s1b, s2r, s2g, s2b;

        // The sprite controls and the slash colour controls share the bottom of the right panel. Each lives in its
        // own container that covers only that area (a bigger one would block clicks on the controls underneath).
        const float GroupX = 410f, GroupY = 306f;

        bool IsGroup(UIElement e) => e != null && (e == spriteGroup || e == slashGroup);
        int editingSlot = -1;
        string lastSpriteLabel;
        bool built;
        SuggestionList suggest;
        int spriteId = 1;
        string spriteText = "";
        string lastSuggestText = "";

        public override void OnInitialize() => Build();

        ItemDefinition Def => editingSlot >= 0 && editingSlot < ItemStore.MaxSlots ? ItemStore.Slots[editingSlot] : null;

        public void Open(int slot)
        {
            editingSlot = slot;
            Build();
            ClosePainter();
            LoadForm();
            SetStatus("Pick a style or edit the settings, then press Save attack.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            if (built && suggest != null)
            {
                UpdateSuggestions();
                UpdateSoundSuggestions();
            }

            if (built && spriteName != null)
            {
                string label;
                // Short: it sits in a narrow space beside the Real AI button.
                if (customBox.Text.Trim().Length > 0)
                    label = "Custom PNG";
                else
                {
                    label = ProjectileID.Search.TryGetName(spriteId, out string name) ? name : spriteId.ToString();
                    if (label.Length > 11) label = label.Substring(0, 10) + "..";
                }

                if (label != lastSpriteLabel)
                {
                    lastSpriteLabel = label;
                    spriteName.SetText(label);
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

            AddText(root, "Attack & Projectile", 20, 14, 1.2f);
            subtitle = AddText(root, "", 20, 48, 0.85f);
            UIHelpers.MakeButton(root, "Done", 710, 10, 90, () => ModContent.GetInstance<UISystem>().ReturnToCreator());
            status = AddText(root, "", 20, 552, 0.8f);

            content = new UIElement();
            content.Width.Set(820, 0);
            content.Height.Set(480, 0);
            content.Top.Set(80, 0);
            root.Append(content);

            AddSubPanel(content, 410, 0, 390, 470);

            // --- left: styles and sword settings ---
            AddText(content, "Attack style (click one to apply)", 20, 0, 0.9f);

            grid = new PresetGrid();
            grid.Left.Set(20, 0);
            grid.Top.Set(28, 0);
            grid.OnSelect = ApplyPreset;
            content.Append(grid);

            UIHelpers.MakeButton(content, "<", 290, -4, 32, () => { grid.TurnPage(-1); UpdateGridPage(); });
            gridPageText = AddText(content, "", 330, 2, 0.8f);
            UIHelpers.MakeButton(content, ">", 368, -4, 32, () => { grid.TurnPage(1); UpdateGridPage(); });
            UpdateGridPage();

            presetInfo = AddText(content, "", 20, 224, 0.8f);

            AddText(content, "Sword", 20, 250, 1f);
            reachBox = Field("Reach %", 20, 130, 276, 100, "100", false, 4);
            useBox = Field("Swing time", 20, 130, 312, 100, "25", false, 3);
            faceBtn = UIHelpers.MakeButton(content, "Face mouse: On", 240, 276, 150, () => { faceMouse = !faceMouse; UpdateToggleTexts(); });
            soundBox = Field("Sound", 20, 130, 348, 190, "sound, item or enemy...", false, 40);
            Hints.Attach(UIHelpers.MakeButton(content, "Play", 326, 348, 64, PlaySound), "Plays the chosen sound so you can hear it.");
            AddText(content, "Reach 100 = normal. Swing time: lower = faster.", 20, 386, 0.75f);
            AddText(content, "Face mouse: turn toward the cursor every swing.", 20, 404, 0.75f);

            Hints.Attach(UIHelpers.MakeButton(content, "Save attack", 20, 430, 200, Save), "Saves everything on this page (and in the Look window). It works in game straight away.");
            Hints.Attach(UIHelpers.MakeButton(content, "Reset", 230, 430, 110, () => { LoadForm(); SetStatus("Reloaded the saved settings."); }), "Throws away unsaved changes and goes back to the last saved settings.");
            AddText(content, "Tip: pick a style, then add your own sprite.", 20, 466, 0.75f);

            // --- right: projectile ---
            enabledBtn = UIHelpers.MakeButton(content, "Shots: Off", 420, 8, 118, () => { enabled = !enabled; UpdateToggleTexts(); });
            swarmBtn = UIHelpers.MakeButton(content, "Swarm: Off", 542, 8, 118, () => { swarm = !swarm; if (swarm) slash = false; UpdateToggleTexts(); });
            slashBtn = UIHelpers.MakeButton(content, "Slash: Off", 664, 8, 126, () => { slash = !slash; if (slash) swarm = false; UpdateToggleTexts(); });

            dmgBox = Field("Damage %", 420, 500, 50, 80, "100", false, 4);
            speedBox = Field("Speed", 596, 690, 50, 90, "10", true, 5);
            lifeBox = Field("Lifetime", 420, 500, 86, 80, "90", false, 4);
            hitsBox = Field("Hits", 596, 690, 86, 90, "1", false, 3);
            gravBox = Field("Gravity", 420, 500, 122, 80, "0", true, 5);
            bounceBox = Field("Bounces", 596, 690, 122, 90, "0", false, 2);
            countBox = Field("Count", 420, 500, 158, 80, "1", false, 1);
            spreadBox = Field("Spread", 596, 690, 158, 90, "0", true, 5);
            sizeBox = Field("Size", 420, 500, 194, 80, "1", true, 5);
            angleBox = Field("Angle", 596, 690, 194, 90, "90", true, 5);

            homingBtn = UIHelpers.MakeButton(content, "Homing: Off", 420, 234, 120, () => { homing = !homing; UpdateToggleTexts(); });
            skyBtn = UIHelpers.MakeButton(content, "From sky: Off", 544, 234, 120, () => { sky = !sky; UpdateToggleTexts(); });
            wallsBtn = UIHelpers.MakeButton(content, "Walls: Off", 668, 234, 122, () => { walls = !walls; UpdateToggleTexts(); });
            spinBtn = UIHelpers.MakeButton(content, "Spin: Off", 420, 270, 120, () => { spin = !spin; UpdateToggleTexts(); });
            returnBtn = UIHelpers.MakeButton(content, "Boomerang: Off", 544, 270, 120, () => { returns = !returns; UpdateToggleTexts(); });
            Hints.Attach(UIHelpers.MakeButton(content, "Look...", 668, 270, 122, OpenLook), "How the projectile looks: its glowing trail, colour, halo, flashes, and an optional explosion.");

            spriteGroup = NewGroup();
            slashGroup = NewGroup();

            fieldParent = spriteGroup;
            spriteBox = Field("Sprite", 420, 480, 312, 210, "type an item name...", false, 40);

            var preview = new ProjectilePreview(
                () => spriteId,
                () => customBox.Text.Trim(),
                () => ParseFloat(angleBox, 90f, 0f, 360f));
            preview.Left.Set(700 - GroupX, 0);
            preview.Top.Set(306 - GroupY, 0);
            preview.Width.Set(82, 0);
            preview.Height.Set(72, 0);
            spriteGroup.Append(preview);

            AddText(spriteGroup, "Custom PNG", 420, 360, 0.8f);
            customBox = new UIInput("none (uses the sprite ID)", false, false, 260);
            customBox.Left.Set(520 - GroupX, 0);
            customBox.Top.Set(354 - GroupY, 0);
            customBox.Width.Set(170, 0);
            customBox.Height.Set(30, 0);
            spriteGroup.Append(customBox);

            Hints.Attach(GroupButton(spriteGroup, "Browse...", 420, 392, 100, BrowseForSprite), "Pick a picture from your computer to use as the projectile.");
            Hints.Attach(GroupButton(spriteGroup, "Paint", 526, 392, 90, OpenPainter), "Draw the projectile yourself, or paint over the chosen sprite.");
            Hints.Attach(GroupButton(spriteGroup, "Clear", 622, 392, 80, () => customBox.Text = ""), "Stop using the custom picture and go back to the Sprite.");
            Hints.Attach(GroupButton(spriteGroup, "Swords...", 708, 392, 82, OpenSwords), "With Swarm on: choose which swords are thrown, including your own items and pictures.");

            pngMaxBox = Field("PNG max size", 420, 530, 426, 64, "48", false, 3);
            AddText(spriteGroup, "px", 600, 432, 0.8f);
            vanillaBtn = GroupButton(spriteGroup, "Real AI: Off", 604, 426, 110, () => { vanillaAI = !vanillaAI; UpdateToggleTexts(); });
            spriteName = AddText(spriteGroup, "", 720, 432, 0.6f);
            AddText(spriteGroup, "Bigger custom PNGs shrink to fit. Swords...: swarm swords.", 420, 460, 0.7f);

            // Slash colours (shown instead of the sprite controls while Slash is on).
            fieldParent = slashGroup;
            AddText(slashGroup, "Slash wave colours", 420, 312, 0.9f);
            s1r = Field("Colour 1", 420, 520, 340, 60, "200", false, 3);
            s1g = Field("", 420, 586, 340, 60, "255", false, 3);
            s1b = Field("", 420, 652, 340, 60, "255", false, 3);
            s2r = Field("Colour 2", 420, 520, 376, 60, "60", false, 3);
            s2g = Field("", 420, 586, 376, 60, "140", false, 3);
            s2b = Field("", 420, 652, 376, 60, "255", false, 3);
            slashRainbowBtn = GroupButton(slashGroup, "Rainbow: Off", 420, 412, 180, () => { slashRainbow = !slashRainbow; UpdateToggleTexts(); });
            slashStyleBtn = GroupButton(slashGroup, "Style: Wispy", 610, 412, 180, () => { slashStyle = (slashStyle + 1) % StyleNames.Length; UpdateToggleTexts(); });
            slashStyleBtn.OnRightClick += (_, _) => { slashStyle = (slashStyle + StyleNames.Length - 1) % StyleNames.Length; UpdateToggleTexts(); };
            AddText(slashGroup, "Colour 1 is the bright core, colour 2 the outer glow.", 420, 450, 0.75f);
            fieldParent = null;

            content.Append(spriteGroup);

            // Added last so the dropdown draws over the fields beneath it.
            suggest = new SuggestionList();
            suggest.Left.Set(480, 0);
            suggest.DrawIcon = DrawProjectileIcon;
            suggest.OnPick = PickSprite;
            content.Append(suggest);

            soundSuggest = new SuggestionList();
            soundSuggest.Left.Set(130, 0);
            soundSuggest.DrawIcon = SoundCatalog.DrawIcon;
            soundSuggest.OnPick = PickSound;
            content.Append(soundSuggest);
            AddHints();
        }

        /// <summary>Hover help for every field and button on this page.</summary>
        void AddHints()
        {
            Hints.Attach(reachBox, "How big the swing is, as a percentage of the sword's size. 100 = normal, 150 = half as big again, so it reaches further.");
            Hints.Attach(useBox, "How long one swing takes, in frames (60 frames = 1 second). Lower = faster swings, and more projectiles.");
            Hints.Attach(faceBtn, "On: you turn to face the mouse cursor when you swing, so you can attack behind you.");
            Hints.Attach(soundBox, "The sound each swing makes. Type what you have in mind: an item (\"Zenith\"), an enemy (\"Zombie\") or a word (\"magic\", \"explosion\") and pick from the list.");
            Hints.Attach(enabledBtn, "Turns the projectile on or off. On: every swing also fires something.");
            Hints.Attach(swarmBtn, "Zenith style: swords loop out to your cursor and back, hurting everything inside their loops.");
            Hints.Attach(slashBtn, "Fires a glowing crescent wave instead of a picture, like the Terra Blade.");
            Hints.Attach(dmgBox, "Projectile damage as a percentage of the sword's damage. 100 = the same, 50 = half, 200 = double.");
            Hints.Attach(speedBox, "How fast it flies. 6 = slow, 12 = normal, 20 or more = very fast.");
            Hints.Attach(lifeBox, "How long it lasts before vanishing, in frames (60 = 1 second), so together with Speed it sets how far it goes.\nSwarm: how long one loop takes. Boomerang: turns back halfway through.\nReal AI: can make a vanilla shot last longer than vanilla, never shorter. Some vanilla shots also slow down or stop by themselves, so raise Speed too.");
            Hints.Attach(hitsBox, "How many enemies it can hit before it disappears. 0 = unlimited: it passes through everything.");
            Hints.Attach(gravBox, "How quickly it falls. 0 = flies straight, 0.1 = gentle arc, 0.3 = drops fast.");
            Hints.Attach(bounceBox, "How many times it bounces off walls before breaking. 0 = it breaks on the first wall.");
            Hints.Attach(countBox, "How many projectiles each swing fires (1 to 8). Swarm: how many swords per swing.");
            Hints.Attach(spreadBox, "When Count is more than 1: how wide they fan out, in degrees. 0 = all in a line, 30 = a narrow fan, 90 = very wide.");
            Hints.Attach(sizeBox, "How big the projectile is. 1 = normal, 2 = twice as big (it also hits a bigger area).");
            Hints.Attach(angleBox, "Turns the picture so it points the way it flies. 90 for pictures drawn pointing up, 0 for pointing right, 45 for pointing up-right like a sword. Ignored when Spin is on.");
            Hints.Attach(homingBtn, "Projectiles curve towards the nearest enemy.");
            Hints.Attach(skyBtn, "Projectiles fall from above the screen onto your cursor, like the Starfury.");
            Hints.Attach(wallsBtn, "On: projectiles fly straight through blocks. Off: walls stop them (or they bounce).");
            Hints.Attach(spinBtn, "The projectile spins as it flies, instead of pointing where it's going.");
            Hints.Attach(returnBtn, "Boomerang: flies out, turns round and comes back to you. Hitting a wall also sends it back.");
            Hints.Attach(spriteBox, "The vanilla projectile picture to use. Type a name and pick from the list.");
            Hints.Attach(customBox, "Your own picture for the projectile, from Browse or Paint. When set, it's used instead of the Sprite.");
            Hints.Attach(vanillaBtn, "On: fires the real vanilla projectile chosen in Sprite, with vanilla's own movement, bouncing, homing and visuals.\nSpeed, Count, Spread, From sky and Damage % still apply; the other settings and the Look window don't.\nBest with things vanilla swords and staffs shoot (beams, sickles, boomerangs, stars). Held things like spears, yoyos and flails won't work properly.");
            Hints.Attach(pngMaxBox, "Custom pictures bigger than this many pixels are shrunk to fit, so a large image doesn't fill the screen. 48 is about a vanilla sword.");
            Hints.Attach(s1r, "Colour 1 is the bright edge of the wave. Red, green and blue, each 0-255.");
            Hints.Attach(s2r, "Colour 2 is where the wave fades out. Red, green and blue, each 0-255.");
            Hints.Attach(slashRainbowBtn, "Cycles through every colour, ignoring Colour 1 and 2.");
            Hints.Attach(slashStyleBtn, "The texture of the wave: smooth, smoky, streaked, fiery, electric and more. Click for the next, right-click for the previous.");
        }

        UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(IsGroup(parent) ? x - GroupX : x, 0);
            t.Top.Set(IsGroup(parent) ? y - GroupY : y, 0);
            parent.Append(t);
            return t;
        }

        UIElement NewGroup()
        {
            var el = new UIElement();
            el.Left.Set(GroupX, 0);
            el.Top.Set(GroupY, 0);
            el.Width.Set(390, 0);
            el.Height.Set(164, 0);
            return el;
        }

        UITextPanel<string> GroupButton(UIElement group, string text, float x, float y, float w, Action onClick) =>
            UIHelpers.MakeButton(group, text, x - GroupX, y - GroupY, w, onClick);

        void ShowGroup()
        {
            HideSuggestions();
            content.RemoveChild(spriteGroup);
            content.RemoveChild(slashGroup);
            content.RemoveChild(suggest);
            content.RemoveChild(soundSuggest);
            content.Append(slash && !swarm ? slashGroup : spriteGroup);
            content.Append(suggest);        // keep the dropdowns on top
            content.Append(soundSuggest);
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

        UIInput Field(string label, float labelX, float boxX, float y, float boxWidth, string placeholder, bool decimals, int maxLength)
        {
            UIElement parent = fieldParent ?? content;
            bool grouped = IsGroup(parent);
            UIText labelText = label.Length > 0 ? AddText(parent, label, labelX, y + 6, 0.8f) : null;
            var box = new UIInput(placeholder, label != "Sprite" && label != "Sound", decimals, maxLength);
            Hints.RegisterLabel(box, labelText);
            box.Left.Set(grouped ? boxX - GroupX : boxX, 0);
            box.Top.Set(grouped ? y - GroupY : y, 0);
            box.Width.Set(boxWidth, 0);
            box.Height.Set(30, 0);
            parent.Append(box);
            return box;
        }

        void UpdateGridPage() => gridPageText?.SetText($"{grid.Page + 1}/{PresetGrid.PageCount}");

        void UpdateToggleTexts()
        {
            UIHelpers.SetButtonText(faceBtn, "Face mouse: " + (faceMouse ? "On" : "Off"), 150);
            faceBtn.BorderColor = faceMouse ? Color.LimeGreen : Color.Black;
            UIHelpers.SetButtonText(enabledBtn, "Shots: " + (enabled ? "On" : "Off"), 118);
            UIHelpers.SetButtonText(swarmBtn, "Swarm: " + (swarm ? "On" : "Off"), 118);
            UIHelpers.SetButtonText(slashBtn, "Slash: " + (slash ? "On" : "Off"), 126);
            UIHelpers.SetButtonText(slashRainbowBtn, "Rainbow: " + (slashRainbow ? "On" : "Off"), 180);
            UIHelpers.SetButtonText(slashStyleBtn, "Style: " + StyleNames[Math.Clamp(slashStyle, 0, StyleNames.Length - 1)], 180);
            slashBtn.BorderColor = slash ? Color.LimeGreen : Color.Black;
            slashRainbowBtn.BorderColor = slashRainbow ? Color.LimeGreen : Color.Black;
            ShowGroup();
            swarmBtn.BorderColor = swarm ? Color.LimeGreen : Color.Black;
            UIHelpers.SetButtonText(homingBtn, "Homing: " + (homing ? "On" : "Off"), 120);
            UIHelpers.SetButtonText(skyBtn, "From sky: " + (sky ? "On" : "Off"), 120);
            UIHelpers.SetButtonText(wallsBtn, "Walls: " + (walls ? "On" : "Off"), 122);
            UIHelpers.SetButtonText(spinBtn, "Spin: " + (spin ? "On" : "Off"), 120);
            UIHelpers.SetButtonText(returnBtn, "Boomerang: " + (returns ? "On" : "Off"), 120);
            if (vanillaBtn != null)
            {
                UIHelpers.SetButtonText(vanillaBtn, "Real AI: " + (vanillaAI ? "On" : "Off"), 110);
                vanillaBtn.BorderColor = vanillaAI ? Color.LimeGreen : Color.Black;
            }
            returnBtn.BorderColor = returns ? Color.LimeGreen : Color.Black;

            enabledBtn.BorderColor = enabled ? Color.LimeGreen : Color.Black;
            homingBtn.BorderColor = homing ? Color.LimeGreen : Color.Black;
            skyBtn.BorderColor = sky ? Color.LimeGreen : Color.Black;
            wallsBtn.BorderColor = walls ? Color.LimeGreen : Color.Black;
            spinBtn.BorderColor = spin ? Color.LimeGreen : Color.Black;
        }

        // ---------- sprite ----------

        static void DrawProjectileIcon(SpriteBatch sb, BossEntry e, Vector2 center, float size)
        {
            Texture2D tex = ProjectileSprites.Resolve(new ProjectileDef { SpriteId = e.Type }, out Rectangle frame);
            if (tex == null) return;
            float scale = Math.Min(1.5f, size / Math.Max(frame.Width, frame.Height));
            sb.Draw(tex, center, frame, Color.White, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
        }

        void SetSprite(int id)
        {
            spriteId = Math.Clamp(id, 1, ProjectileID.Count - 1);
            spriteText = ProjectileID.Search.TryGetName(spriteId, out string name) ? name : spriteId.ToString();
            spriteBox.Text = spriteText;
            lastSuggestText = spriteText;
        }

        void PickSprite(BossEntry entry)
        {
            SetSprite(entry.Type);
            customBox.Text = "";   // choosing a vanilla sprite replaces a custom one
            HideSuggestions();
            SetStatus("Sprite set. Press Save attack to keep it.");
        }

        void HideSuggestions()
        {
            if (suggest != null && suggest.Entries.Count > 0)
                suggest.SetEntriesBelow(new List<BossEntry>(), 210, 346);
        }

        // ---------- sound ----------

        void SetSound(string name)
        {
            soundName = name;
            soundText = name;
            soundBox.Text = name;
            lastSoundSuggest = name;
        }

        void PickSound(BossEntry entry)
        {
            SetSound(entry.Name);
            HideSoundSuggestions();
            PlaySound();
            string users = SoundCatalog.UsedBy(entry.Name, 3);
            SetStatus(users.Length > 0
                ? $"Sound set to {entry.Name} (used by {users}). Press Save attack to keep it."
                : $"Sound set to {entry.Name}. Press Save attack to keep it.");
        }

        // The sound list opens upward from the box (there's no room below it) and is wide enough to show who uses each sound.
        const float SoundListWidth = 380f, SoundListBottom = 346f;

        void HideSoundSuggestions()
        {
            if (soundSuggest != null && soundSuggest.Entries.Count > 0)
                soundSuggest.SetEntries(new List<BossEntry>(), SoundListWidth, SoundListBottom);
        }

        void UpdateSoundSuggestions()
        {
            string text = soundBox.Text.Trim();
            bool show = text.Length > 0 && (soundBox.Focused || soundSuggest.IsMouseHovering) && text != soundText;
            if (!show)
            {
                HideSoundSuggestions();
                if (!soundBox.Focused && text != soundText)
                {
                    string exact = SoundCatalog.FindExact(text);
                    SetSound(exact ?? soundName);
                }
                lastSoundSuggest = "";
                return;
            }

            if (text != lastSoundSuggest)
            {
                lastSoundSuggest = text;
                soundSuggest.SetEntries(SoundCatalog.Search(text, 8), SoundListWidth, SoundListBottom);
            }
        }

        /// <summary>Plays the chosen sound so it can be auditioned without swinging.</summary>
        void PlaySound()
        {
            string name = SoundCatalog.FindExact(soundBox.Text) ?? soundName;
            if (SoundCatalog.TryGet(name, out SoundStyle style))
                SoundEngine.PlaySound(style);
        }

        void UpdateSuggestions()
        {
            string text = spriteBox.Text.Trim();
            bool show = text.Length > 0 && (spriteBox.Focused || suggest.IsMouseHovering) && text != spriteText;
            if (!show)
            {
                HideSuggestions();
                if (!spriteBox.Focused && text != spriteText)
                {
                    // Left the box without picking: accept an exact name, otherwise go back to the current sprite.
                    int exact = ProjectileCatalog.FindExact(text);
                    SetSprite(exact > 0 ? exact : spriteId);
                }
                lastSuggestText = "";
                return;
            }

            if (text != lastSuggestText)
            {
                lastSuggestText = text;
                suggest.SetEntriesBelow(ProjectileCatalog.Search(text, 6), 210, 346);
            }
        }

        void BrowseForSprite()
        {
            if (Main.dedServ) return;

            var dialog = new NativeFileDialog();
            var filters = new[] { new ExtensionFilter("Image Files", "png", "jpg", "jpeg") };
            string path = dialog.OpenFilePanel("Select a projectile sprite", filters);
            if (!string.IsNullOrEmpty(path))
                customBox.Text = path;
        }

        /// <summary>The shot as currently set up in the form, for the Look window's preview.</summary>
        ProjectileDef PreviewDef() => new ProjectileDef
        {
            SpriteId = spriteId,
            CustomSpritePath = customBox.Text.Trim(),
            SpriteAngle = ParseFloat(angleBox, 90f, 0f, 360f),
            Size = ParseFloat(sizeBox, 1f, 0.25f, 4f),
            CustomSpriteMax = ParseInt(pngMaxBox, 48, 8, 512),
            Speed = ParseFloat(speedBox, 10f, 1f, 40f),
            Spin = spin,
            Slash = slash && !swarm,
            SlashStyle = slashStyle,
            SlashRainbow = slashRainbow,
            SlashR1 = ParseInt(s1r, 200, 0, 255), SlashG1 = ParseInt(s1g, 255, 0, 255), SlashB1 = ParseInt(s1b, 255, 0, 255),
            SlashR2 = ParseInt(s2r, 60, 0, 255), SlashG2 = ParseInt(s2g, 140, 0, 255), SlashB2 = ParseInt(s2b, 255, 0, 255),
        };

        /// <summary>Trail, glow, flashes and explosion. Edits are kept here until Save attack.</summary>
        void OpenLook()
        {
            if (Def == null) return;
            if (swarm)
            {
                SetStatus("Swarm swords have their own look; use Swords... to choose them.");
                return;
            }
            ModContent.GetInstance<UISystem>().OpenLookState(Def.Name, look, PreviewDef);
        }

        /// <summary>Choose which sword sprites a Zenith-style swarm throws.</summary>
        void OpenSwords()
        {
            if (Def == null) return;
            if (!swarm)
            {
                SetStatus("Turn Swarm on to throw Zenith-style swords; then choose them here.");
                return;
            }
            ModContent.GetInstance<UISystem>().OpenSwarmState(editingSlot);
        }

        void OpenPainter()
        {
            if (painter == null)
            {
                painter = new SpritePainter(path =>
                {
                    customBox.Text = path;
                    SetStatus("Sprite painted. Press Save attack to use it.");
                }, ClosePainter);
            }

            // "Start from: Sprite" loads the projectile sprite picked on this page.
            painter.ChosenSprite = () =>
            {
                var d = new ProjectileDef { SpriteId = spriteId };
                Texture2D t = ProjectileSprites.Resolve(d, out Rectangle f);
                return (t, f);
            };
            painter.Open("Projectile", customBox.Text);
            if (!HasChild(painter))
                Append(painter);
        }

        void ClosePainter()
        {
            if (painter != null && HasChild(painter))
                RemoveChild(painter);
        }

        // ---------- form <-> item ----------

        static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        void LoadForm()
        {
            ItemDefinition def = Def;
            if (def == null) return;

            subtitle.SetText("Editing: " + def.Name);
            ProjectileDef p = def.Projectile ?? new ProjectileDef();

            reachBox.Text = ((int)Math.Round(def.Reach * 100f)).ToString();
            faceMouse = def.FaceMouse;
            SetSound(SoundCatalog.TryGet(def.SoundName, out _) ? def.SoundName : SoundCatalog.DefaultName);
            useBox.Text = def.UseTime.ToString();

            enabled = p.Enabled;
            homing = p.Homing;
            sky = p.FromSky;
            walls = p.PassWalls;
            spin = p.Spin;
            swarm = p.Swarm;
            slash = p.Slash;
            slashRainbow = p.SlashRainbow;
            slashStyle = Math.Clamp(p.SlashStyle, 0, StyleNames.Length - 1);
            LoadSlashColours(p);
            returns = p.Returns;
            vanillaAI = p.UseVanillaAI;
            look = (p.Look ?? new ProjectileLook()).Clone();

            dmgBox.Text = p.DamagePercent.ToString();
            speedBox.Text = F(p.Speed);
            lifeBox.Text = p.Lifetime.ToString();
            hitsBox.Text = p.Hits.ToString();
            gravBox.Text = F(p.Gravity);
            bounceBox.Text = p.Bounces.ToString();
            countBox.Text = p.Count.ToString();
            spreadBox.Text = F(p.Spread);
            sizeBox.Text = F(p.Size);
            angleBox.Text = F(p.SpriteAngle);
            SetSprite(p.SpriteId);
            customBox.Text = p.CustomSpritePath ?? "";
            pngMaxBox.Text = p.CustomSpriteMax.ToString();

            grid.Selected = -1;
            presetInfo.SetText("Pick a style, then tweak anything on the right.");
            UpdateToggleTexts();
        }

        void ApplyPreset(AttackPreset preset)
        {
            presetInfo.SetText(preset.Name + ": " + preset.Blurb);

            reachBox.Text = ((int)Math.Round(preset.Reach * 100f)).ToString();
            useBox.Text = preset.UseTime.ToString();

            ProjectileDef p = preset.Projectile;
            if (p == null)
            {
                enabled = false;
            }
            else
            {
                enabled = true;
                homing = p.Homing;
                sky = p.FromSky;
                walls = p.PassWalls;
                spin = p.Spin;
                swarm = p.Swarm;
                slash = p.Slash;
                slashRainbow = p.SlashRainbow;
                slashStyle = Math.Clamp(p.SlashStyle, 0, StyleNames.Length - 1);
                LoadSlashColours(p);
                returns = p.Returns;
                vanillaAI = p.UseVanillaAI;
                look = (p.Look ?? new ProjectileLook()).Clone();

                dmgBox.Text = p.DamagePercent.ToString();
                speedBox.Text = F(p.Speed);
                lifeBox.Text = p.Lifetime.ToString();
                hitsBox.Text = p.Hits.ToString();
                gravBox.Text = F(p.Gravity);
                bounceBox.Text = p.Bounces.ToString();
                countBox.Text = p.Count.ToString();
                spreadBox.Text = F(p.Spread);
                sizeBox.Text = F(p.Size);
                angleBox.Text = F(p.SpriteAngle);
                SetSprite(AttackPresets.ProjectileIdByName(preset.ProjectileName));
                customBox.Text = "";
            }

            UpdateToggleTexts();
            SetStatus($"Applied \"{preset.Name}\". Press Save attack to keep it.");
        }

        void Save()
        {
            ItemDefinition def = Def;
            if (def == null) return;

            def.Reach = ParseFloat(reachBox, 100f, 25f, 400f) / 100f;
            def.FaceMouse = faceMouse;
            def.UseTime = ParseInt(useBox, def.UseTime, 1, 200);
            string typedSound = SoundCatalog.FindExact(soundBox.Text);
            if (typedSound != null)
                SetSound(typedSound);
            def.SoundName = soundName;

            ProjectileDef p = def.Projectile ?? (def.Projectile = new ProjectileDef());
            p.Enabled = enabled;
            p.Homing = homing;
            p.FromSky = sky;
            p.PassWalls = walls;
            p.Spin = spin;
            p.Swarm = swarm;
            p.Slash = slash;
            p.SlashRainbow = slashRainbow;
            p.SlashStyle = slashStyle;
            p.Returns = returns;
            p.UseVanillaAI = vanillaAI;
            p.Look = look.Clone();
            p.SlashR1 = ParseInt(s1r, 200, 0, 255); p.SlashG1 = ParseInt(s1g, 255, 0, 255); p.SlashB1 = ParseInt(s1b, 255, 0, 255);
            p.SlashR2 = ParseInt(s2r, 60, 0, 255); p.SlashG2 = ParseInt(s2g, 140, 0, 255); p.SlashB2 = ParseInt(s2b, 255, 0, 255);

            p.DamagePercent = ParseInt(dmgBox, 100, 1, 1000);
            p.Speed = ParseFloat(speedBox, 10f, 1f, 40f);
            p.Lifetime = ParseInt(lifeBox, 90, 5, 1200);
            p.Hits = ParseInt(hitsBox, 1, 0, 100);
            p.Gravity = ParseFloat(gravBox, 0f, 0f, 1f);
            p.Bounces = ParseInt(bounceBox, 0, 0, 20);
            p.Count = ParseInt(countBox, 1, 1, 8);
            p.Spread = ParseFloat(spreadBox, 0f, 0f, 120f);
            p.Size = ParseFloat(sizeBox, 1f, 0.25f, 4f);
            p.SpriteAngle = ParseFloat(angleBox, 90f, 0f, 360f);
            p.CustomSpriteMax = ParseInt(pngMaxBox, 48, 8, 512);
            int typed = ProjectileCatalog.FindExact(spriteBox.Text);
            if (typed > 0 && spriteBox.Text.Trim() != spriteText)
                SetSprite(typed);
            p.SpriteId = spriteId;

            // Keep our own copy of an uploaded sprite so it survives the original file moving.
            p.CustomSpritePath = ItemStore.StoreSpriteCopy(customBox.Text.Trim());
            customBox.Text = p.CustomSpritePath;

            ItemStore.Save();   // also makes items you already hold pick up the change
            SetStatus($"Saved the attack for \"{def.Name}\".");
        }

        void LoadSlashColours(ProjectileDef p)
        {
            s1r.Text = p.SlashR1.ToString(); s1g.Text = p.SlashG1.ToString(); s1b.Text = p.SlashB1.ToString();
            s2r.Text = p.SlashR2.ToString(); s2g.Text = p.SlashG2.ToString(); s2b.Text = p.SlashB2.ToString();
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
