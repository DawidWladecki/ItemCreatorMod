using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>
    /// A drag-to-pick colour picker: a square for saturation (left to right) and brightness (bottom to top),
    /// and a strip beside it for the hue. It reads and writes the colour through the two callbacks, so typing
    /// numbers into the red/green/blue boxes moves the picker, and dragging the picker fills in the boxes.
    /// </summary>
    public class ColorPicker : UIElement
    {
        const int Gap = 8;
        const int HueWidth = 18;
        const int Cells = 24;          // the square is drawn as Cells x Cells blocks of colour

        readonly Func<Color> getColor;
        readonly Action<Color> setColor;
        readonly int size;             // the square is size x size pixels

        float hue, sat = 1f, val = 1f;
        Color lastSeen;
        bool haveSeen;
        int dragging;                  // 0 none, 1 square, 2 hue strip
        bool wasDown;                  // mouse button state last frame, to spot a fresh press

        public ColorPicker(Func<Color> getColor, Action<Color> setColor, int size)
        {
            this.getColor = getColor;
            this.setColor = setColor;
            this.size = size;
            Width.Set(size + Gap + HueWidth, 0);
            Height.Set(size, 0);
        }

        Rectangle SquareRect()
        {
            CalculatedStyle d = GetDimensions();
            return new Rectangle((int)d.X, (int)d.Y, size, size);
        }

        Rectangle HueRect()
        {
            CalculatedStyle d = GetDimensions();
            return new Rectangle((int)d.X + size + Gap, (int)d.Y, HueWidth, size);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            // The press is detected here rather than through the UI's mouse-down event: that event goes only to the
            // topmost element under the cursor, so anything layered over the picker (even an invisible one) would
            // swallow it and the picker would never start dragging.
            bool down = Main.mouseLeft;
            bool pressed = down && !wasDown;
            wasDown = down;
            if (pressed && dragging == 0)
            {
                Point m = Main.MouseScreen.ToPoint();
                if (SquareRect().Contains(m)) dragging = 1;
                else if (HueRect().Contains(m)) dragging = 2;
            }

            if (dragging != 0)
            {
                Main.LocalPlayer.mouseInterface = true;
                if (Main.mouseLeft) Drag();
                else dragging = 0;
                return;
            }

            // Follow the colour when it changes elsewhere (typed into the boxes, a style applied, a different colour picked).
            Color c = getColor();
            if (!haveSeen || c != lastSeen)
            {
                haveSeen = true;
                lastSeen = c;
                ToHsv(c, out float h, out float s, out float v);
                if (s > 0.01f && v > 0.01f) hue = h;   // greys and black have no hue of their own: keep the old one
                if (v > 0.01f) sat = s;
                val = v;
            }
        }

        void Drag()
        {
            Vector2 m = Main.MouseScreen;
            if (dragging == 1)
            {
                Rectangle r = SquareRect();
                sat = Math.Clamp((m.X - r.X) / r.Width, 0f, 1f);
                val = 1f - Math.Clamp((m.Y - r.Y) / r.Height, 0f, 1f);
            }
            else
            {
                Rectangle r = HueRect();
                hue = Math.Clamp((m.Y - r.Y) / r.Height, 0f, 0.999f);
            }

            Color c = FromHsv(hue, sat, val);
            lastSeen = c;
            haveSeen = true;
            setColor(c);
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            Rectangle sq = SquareRect();
            Rectangle hr = HueRect();

            // Saturation / brightness square for the current hue.
            for (int i = 0; i < Cells; i++)
            {
                int x0 = sq.X + i * sq.Width / Cells, x1 = sq.X + (i + 1) * sq.Width / Cells;
                for (int j = 0; j < Cells; j++)
                {
                    int y0 = sq.Y + j * sq.Height / Cells, y1 = sq.Y + (j + 1) * sq.Height / Cells;
                    Color c = FromHsv(hue, (i + 0.5f) / Cells, 1f - (j + 0.5f) / Cells);
                    spriteBatch.Draw(px, new Rectangle(x0, y0, x1 - x0, y1 - y0), c);
                }
            }

            // Hue strip.
            const int hueCells = 48;
            for (int j = 0; j < hueCells; j++)
            {
                int y0 = hr.Y + j * hr.Height / hueCells, y1 = hr.Y + (j + 1) * hr.Height / hueCells;
                spriteBatch.Draw(px, new Rectangle(hr.X, y0, hr.Width, y1 - y0), FromHsv((j + 0.5f) / hueCells, 1f, 1f));
            }

            IconDraw.Outline(spriteBatch, sq, Color.Black, 1);
            IconDraw.Outline(spriteBatch, hr, Color.Black, 1);

            // Markers: a small ring on the square, a bar on the strip.
            int mx = sq.X + (int)(sat * (sq.Width - 1)), my = sq.Y + (int)((1f - val) * (sq.Height - 1));
            Color ring = val > 0.6f && sat < 0.5f ? Color.Black : Color.White;
            IconDraw.Outline(spriteBatch, new Rectangle(mx - 4, my - 4, 9, 9), ring, 2);

            int hy = hr.Y + (int)(hue * (hr.Height - 1));
            IconDraw.Outline(spriteBatch, new Rectangle(hr.X - 2, hy - 2, hr.Width + 4, 5), Color.White, 2);

            if (IsMouseHovering || dragging != 0)
                Main.LocalPlayer.mouseInterface = true;
        }

        // ---------- colour maths ----------

        public static Color FromHsv(float h, float s, float v)
        {
            h = (h % 1f + 1f) % 1f * 6f;
            int sector = (int)h;
            float f = h - sector;
            float p = v * (1f - s), q = v * (1f - s * f), t = v * (1f - s * (1f - f));
            float r, g, b;
            switch (sector)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
            return new Color((int)Math.Round(r * 255), (int)Math.Round(g * 255), (int)Math.Round(b * 255));
        }

        public static void ToHsv(Color c, out float h, out float s, out float v)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            float delta = max - min;
            v = max;
            s = max <= 0f ? 0f : delta / max;
            if (delta <= 0f) { h = 0f; return; }
            if (max == r) h = (g - b) / delta;
            else if (max == g) h = 2f + (b - r) / delta;
            else h = 4f + (r - g) / delta;
            h /= 6f;
            if (h < 0f) h += 1f;
        }
    }
}
