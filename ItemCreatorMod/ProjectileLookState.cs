using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>
    /// A shot flying a figure-of-eight inside a box, drawn with the same trail and glow code as in the world,
    /// so changes in the Look window can be judged straight away.
    /// </summary>
    public class ProjectileLookPreview : UIPanel
    {
        const int Capacity = 32;
        readonly Func<ProjectileDef> getDef;
        readonly Func<ProjectileLook> getLook;
        readonly Vector2[] pos = new Vector2[Capacity];
        readonly float[] rot = new float[Capacity];
        int count;
        float phase, spinRot;

        public ProjectileLookPreview(Func<ProjectileDef> getDef, Func<ProjectileLook> getLook)
        {
            this.getDef = getDef;
            this.getLook = getLook;
            SetPadding(0);
            BackgroundColor = new Color(8, 10, 22) * 0.95f;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);

            ProjectileDef d = getDef?.Invoke();
            ProjectileLook look = getLook?.Invoke();
            if (d == null || look == null) return;

            CalculatedStyle dims = GetInnerDimensions();
            Vector2 corner = dims.Position();
            Vector2 size = new Vector2(dims.Width, dims.Height);

            // Figure-of-eight path; speed loosely follows the shot's own speed.
            float step = 0.012f + Math.Clamp(d.Speed, 1f, 40f) * 0.0012f;
            phase = (phase + step) % MathHelper.TwoPi;
            Vector2 here = size / 2f + new Vector2((float)Math.Cos(phase) * size.X * 0.36f, (float)Math.Sin(phase * 2f) * size.Y * 0.28f);
            Vector2 next = size / 2f + new Vector2((float)Math.Cos(phase + 0.01f) * size.X * 0.36f, (float)Math.Sin((phase + 0.01f) * 2f) * size.Y * 0.28f);
            float heading = (next - here).ToRotation();

            float rotation;
            if (d.Slash) rotation = heading;
            else if (d.Spin) rotation = spinRot += 0.35f;
            else rotation = heading + MathHelper.ToRadians(d.SpriteAngle);

            for (int i = Capacity - 1; i > 0; i--)
            {
                pos[i] = pos[i - 1];
                rot[i] = rot[i - 1];
            }
            pos[0] = here;
            rot[0] = rotation;
            count = Math.Min(Capacity, count + 1);
            int trail = Math.Min(count, Math.Clamp(look.TrailLength, 2, Capacity));

            if (d.Slash)
            {
                DrawSlash(spriteBatch, d, look, corner, trail);
                return;
            }

            Texture2D tex = ProjectileSprites.Resolve(d, out Rectangle frame);
            if (tex == null) return;
            Color glow = ProjectileFx.LookColor(look, tex, CustomProjectile.SpriteKey(d), 0f);

            // Shown a little larger than in game, so small sprites are easy to judge.
            // The in-game scale, enlarged a little for tiny sprites so they're easy to judge here.
            float scale = ProjectileSprites.DrawScale(d, tex, frame);
            float drawnPx = Math.Max(1f, Math.Max(frame.Width, frame.Height) * scale);
            scale *= Math.Clamp(40f / drawnPx, 1f, 2.5f);

            if (look.Trail)
                ProjectileFx.Trail(spriteBatch, tex, frame, pos, rot, trail, corner, glow, scale, 1f);
            if (look.Glow)
                ProjectileFx.Halo(spriteBatch, corner + here, glow, Math.Max(frame.Width, frame.Height) * scale * 2.2f, 0.45f);
            spriteBatch.Draw(tex, corner + here, frame, Color.White, rotation, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
        }

        void DrawSlash(SpriteBatch sb, ProjectileDef d, ProjectileLook look, Vector2 corner, int trail)
        {
            Texture2D body = VfxArcLayer.WaveTexture(false, d.SlashStyle);
            Texture2D core = VfxArcLayer.WaveTexture(true, d.SlashStyle);
            Color outer = new Color(d.SlashR2, d.SlashG2, d.SlashB2), inner = new Color(d.SlashR1, d.SlashG1, d.SlashB1);
            if (d.SlashRainbow)
            {
                float hue = (Main.GlobalTimeWrappedHourly * 0.5f) % 1f;
                outer = Main.hslToRgb(hue, 1f, 0.55f);
                inner = Main.hslToRgb((hue + 0.08f) % 1f, 0.7f, 0.85f);
            }

            Vector2 origin = new Vector2(VfxArcLayer.TexSize / 2f + VfxArcLayer.TexRadius * 0.97f, VfxArcLayer.TexSize / 2f);
            float scale = 40f * Math.Clamp(d.Size, 0.5f, 2f) / VfxArcLayer.TexRadius;

            if (look.Trail)
            {
                for (int i = trail - 1; i >= 1; i -= 2)
                {
                    float age = i / (float)trail;
                    sb.Draw(body, corner + pos[i], null, VfxArcLayer.Tinted(outer, (1f - age) * (1f - age) * 0.4f), rot[i], origin,
                        scale * (1f - age * 0.15f), SpriteEffects.None, 0f);
                }
            }
            sb.Draw(body, corner + pos[0], null, VfxArcLayer.Tinted(outer, 1f), rot[0], origin, scale, SpriteEffects.None, 0f);
            sb.Draw(core, corner + pos[0], null, VfxArcLayer.Tinted(inner, 1f), rot[0], origin, scale, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// How a shot looks: its trail and colour, glow, flashes when it's fired and when it ends, and an optional
    /// explosion. Edits the Attack page's settings directly; they're kept when you press Save attack there.
    /// </summary>
    public class ProjectileLookState : UIState
    {
        static readonly string[] ColorModes = { "From sprite", "Custom", "Rainbow" };
        static string[] FlashNames => VfxFlashLayer.FlashNames;

        UIPanel root;
        UIText subtitle, status;
        UITextPanel<string> trailBtn, colorBtn, glowBtn, launchBtn, endBtn;
        UIInput lengthBox, rBox, gBox, bBox, explodeBox;
        ProjectileLook look = new ProjectileLook();
        Func<ProjectileDef> preview;
        bool built;

        public override void OnInitialize() => Build();

        public void Open(string itemName, ProjectileLook editing, Func<ProjectileDef> previewDef)
        {
            Build();
            look = editing ?? new ProjectileLook();
            preview = previewDef;
            subtitle.SetText("Editing: " + itemName);

            lengthBox.Text = look.TrailLength.ToString();
            rBox.Text = look.R.ToString();
            gBox.Text = look.G.ToString();
            bBox.Text = look.B.ToString();
            explodeBox.Text = look.ExplodeRadius.ToString();
            UpdateTexts();
            SetStatus("Changes show in the preview. Press Save attack on the Attack page to keep them.");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            // Typed values apply straight away, so the preview follows along.
            if (built)
            {
                look.TrailLength = ParseInt(lengthBox, look.TrailLength, 2, 30);
                look.R = ParseInt(rBox, look.R, 0, 255);
                look.G = ParseInt(gBox, look.G, 0, 255);
                look.B = ParseInt(bBox, look.B, 0, 255);
                look.ExplodeRadius = ParseInt(explodeBox, look.ExplodeRadius, 0, 400);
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

            AddText(root, "Projectile look", 20, 14, 1.2f);
            subtitle = AddText(root, "", 20, 48, 0.85f);
            UIHelpers.MakeButton(root, "Done", 710, 10, 90, () => ModContent.GetInstance<UISystem>().ReturnToAttack());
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

            // --- left: trail and colour ---
            AddText(content, "Trail and colour", 20, 0, 0.9f);
            trailBtn = UIHelpers.MakeButton(content, "Trail: On", 20, 28, 180, () => { look.Trail = !look.Trail; UpdateTexts(); });
            AddText(content, "Length", 214, 34, 0.8f);
            lengthBox = Box(content, 290, 28, 70, "10");

            colorBtn = UIHelpers.MakeButton(content, "Colour: From sprite", 20, 70, 340, () => { look.ColorMode = (look.ColorMode + 1) % ColorModes.Length; UpdateTexts(); });
            colorBtn.OnRightClick += (_, _) => { look.ColorMode = (look.ColorMode + ColorModes.Length - 1) % ColorModes.Length; UpdateTexts(); };

            var picker = new ColorPicker(() => new Color(ParseInt(rBox, 255, 0, 255), ParseInt(gBox, 255, 0, 255), ParseInt(bBox, 255, 0, 255)),
                c =>
                {
                    rBox.Text = c.R.ToString();
                    gBox.Text = c.G.ToString();
                    bBox.Text = c.B.ToString();
                    look.ColorMode = 1;   // dragging the picker means you want your own colour
                    UpdateTexts();
                }, 120);
            picker.Left.Set(20, 0);
            picker.Top.Set(112, 0);
            content.Append(picker);

            AddText(content, "Red", 190, 118, 0.8f);
            rBox = Box(content, 250, 112, 60, "150");
            AddText(content, "Green", 190, 156, 0.8f);
            gBox = Box(content, 250, 150, 60, "220");
            AddText(content, "Blue", 190, 194, 0.8f);
            bBox = Box(content, 250, 188, 60, "255");

            glowBtn = UIHelpers.MakeButton(content, "Glow halo: On", 20, 248, 180, () => { look.Glow = !look.Glow; UpdateTexts(); });

            AddText(content, "Trail: a glowing streak behind the shot. Length is", 20, 296, 0.75f);
            AddText(content, "how many frames of it (2-30).", 20, 314, 0.75f);
            AddText(content, "Colour: \"From sprite\" picks the sprite's own colour.", 20, 338, 0.75f);
            AddText(content, "Dragging the picker switches to Custom.", 20, 356, 0.75f);
            AddText(content, "Slash waves use their own colours unless Custom", 20, 380, 0.75f);
            AddText(content, "or Rainbow is chosen here.", 20, 398, 0.75f);

            // --- right: flashes, explosion, preview ---
            AddText(content, "Flashes and explosion", 420, 0, 0.9f);
            launchBtn = UIHelpers.MakeButton(content, "Launch flash: None", 420, 28, 370, () => Cycle(true, 1));
            launchBtn.OnRightClick += (_, _) => Cycle(true, -1);
            endBtn = UIHelpers.MakeButton(content, "End flash: None", 420, 64, 370, () => Cycle(false, 1));
            endBtn.OnRightClick += (_, _) => Cycle(false, -1);

            AddText(content, "Explosion radius", 420, 108, 0.8f);
            explodeBox = Box(content, 560, 102, 80, "0");
            AddText(content, "px (0 = none)", 650, 108, 0.8f);
            AddText(content, "When the shot ends it explodes, hurting everything", 420, 138, 0.75f);
            AddText(content, "in range. Flashes use the trail colour.", 420, 156, 0.75f);

            var prev = new ProjectileLookPreview(() => preview?.Invoke(), () => look);
            prev.Left.Set(420, 0);
            prev.Top.Set(186, 0);
            prev.Width.Set(370, 0);
            prev.Height.Set(270, 0);
            content.Append(prev);

            Hints.Attach(trailBtn, "A glowing streak left behind the projectile as it flies.");
            Hints.Attach(lengthBox, "How long the trail is, in frames of movement (2-30). Longer = a longer streak.");
            Hints.Attach(colorBtn, "The trail and glow colour:\nFrom sprite - picked automatically from the projectile's picture.\nCustom - the colour below.\nRainbow - cycles through every colour.");
            Hints.Attach(rBox, "Red, green and blue (0-255) of the Custom colour. Dragging in the colour picker sets these.");
            Hints.Attach(glowBtn, "A soft halo of light around the projectile.");
            Hints.Attach(launchBtn, "A flash of light where the projectile is fired. Click for the next style, right-click for the previous.");
            Hints.Attach(endBtn, "A flash of light where the projectile disappears or hits. Click for the next style, right-click for the previous.");
            Hints.Attach(explodeBox, "When the projectile ends, it explodes and damages every enemy within this many pixels. 0 = no explosion.\nFor scale: a tile is 16 pixels, so 64 = 4 tiles.");
            Hints.Attach(prev, "A live preview of your projectile with these settings.");
        }

        void Cycle(bool launch, int delta)
        {
            int n = FlashNames.Length;
            if (launch) look.LaunchFlash = (look.LaunchFlash + delta + n) % n;
            else look.EndFlash = (look.EndFlash + delta + n) % n;
            UpdateTexts();
        }

        void UpdateTexts()
        {
            UIHelpers.SetButtonText(trailBtn, "Trail: " + (look.Trail ? "On" : "Off"), 180);
            trailBtn.BorderColor = look.Trail ? Color.LimeGreen : Color.Black;
            UIHelpers.SetButtonText(colorBtn, "Colour: " + ColorModes[Math.Clamp(look.ColorMode, 0, ColorModes.Length - 1)], 340);
            UIHelpers.SetButtonText(glowBtn, "Glow halo: " + (look.Glow ? "On" : "Off"), 180);
            glowBtn.BorderColor = look.Glow ? Color.LimeGreen : Color.Black;
            UIHelpers.SetButtonText(launchBtn, "Launch flash: " + FlashNames[Math.Clamp(look.LaunchFlash, 0, FlashNames.Length - 1)], 370);
            launchBtn.BorderColor = look.LaunchFlash > 0 ? Color.LimeGreen : Color.Black;
            UIHelpers.SetButtonText(endBtn, "End flash: " + FlashNames[Math.Clamp(look.EndFlash, 0, FlashNames.Length - 1)], 370);
            endBtn.BorderColor = look.EndFlash > 0 ? Color.LimeGreen : Color.Black;
        }

        static UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            parent.Append(t);
            return t;
        }

        static UIInput Box(UIElement parent, float x, float y, float w, string placeholder)
        {
            var box = new UIInput(placeholder, true, false, 3);
            box.Left.Set(x, 0);
            box.Top.Set(y, 0);
            box.Width.Set(w, 0);
            box.Height.Set(30, 0);
            parent.Append(box);
            return box;
        }

        void SetStatus(string text) => status?.SetText(text);

        static int ParseInt(UIInput box, int fallback, int min, int max) =>
            int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? Math.Clamp(v, min, max) : fallback;
    }
}
