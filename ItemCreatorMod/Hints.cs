using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>
    /// Hover help. Attach a plain-English explanation to any field or button; hovering it (or the field's label)
    /// for a moment shows the explanation next to the cursor. Meant for players who have never modded.
    /// </summary>
    public static class Hints
    {
        /// <summary>Frames to hover before the help appears, so it doesn't flicker as the mouse passes over.</summary>
        const int Delay = 12;
        const int WrapChars = 56;

        static readonly Dictionary<UIElement, UIElement> labels = new Dictionary<UIElement, UIElement>();
        static string hovered, lastHovered;
        static int hoverFrames;

        /// <summary>Remember a field's label, so hovering the label shows the field's help too.</summary>
        public static void RegisterLabel(UIElement field, UIElement label)
        {
            if (field != null && label != null)
                labels[field] = label;
        }

        /// <summary>Show text while the element (or its registered label) is hovered.</summary>
        public static T Attach<T>(T element, string text) where T : UIElement
        {
            if (element == null || string.IsNullOrWhiteSpace(text)) return element;
            string wrapped = Wrap(text);
            element.OnUpdate += e => { if (e.IsMouseHovering) hovered = wrapped; };
            if (labels.TryGetValue(element, out UIElement label))
                label.OnUpdate += e => { if (e.IsMouseHovering) hovered = wrapped; };
            return element;
        }

        /// <summary>Call before the UI updates each frame.</summary>
        public static void BeginFrame()
        {
            lastHovered = hovered;
            hovered = null;
        }

        /// <summary>Call after the UI has drawn: shows the help through the game's own mouse-text box.</summary>
        public static void Draw()
        {
            if (hovered == null || hovered != lastHovered)
            {
                hoverFrames = hovered == null ? 0 : 1;
                return;
            }
            hoverFrames++;
            // Never replace something the UI is already showing at the cursor (item names, preset names...).
            if (hoverFrames >= Delay && string.IsNullOrEmpty(Main.hoverItemName))
                Main.hoverItemName = hovered;
        }

        public static void Clear() => labels.Clear();

        /// <summary>Breaks long help into lines; explicit line breaks are kept.</summary>
        static string Wrap(string text)
        {
            var sb = new StringBuilder();
            foreach (string paragraph in text.Split('\n'))
            {
                if (sb.Length > 0) sb.Append('\n');
                int lineLength = 0;
                foreach (string word in paragraph.Split(' '))
                {
                    if (word.Length == 0) continue;
                    if (lineLength > 0 && lineLength + 1 + word.Length > WrapChars)
                    {
                        sb.Append('\n');
                        lineLength = 0;
                    }
                    else if (lineLength > 0)
                    {
                        sb.Append(' ');
                        lineLength++;
                    }
                    sb.Append(word);
                    lineLength += word.Length;
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Rarity picker: twelve coloured blocks (click or drag), with the chosen rarity's name and a vanilla example
    /// written underneath in that colour. Rarity only colours the item's name.
    /// </summary>
    public class RaritySlider : UIElement
    {
        // Vanilla rarity colours, 0 (white) to 11 (purple).
        public static readonly Color[] Colors =
        {
            new Color(255, 255, 255), new Color(150, 150, 255), new Color(150, 255, 150), new Color(255, 200, 150),
            new Color(255, 150, 150), new Color(255, 150, 255), new Color(210, 160, 255), new Color(150, 255, 10),
            new Color(255, 255, 10), new Color(5, 200, 255), new Color(255, 40, 100), new Color(180, 40, 255),
        };

        public static readonly string[] Names =
        {
            "White", "Blue", "Green", "Orange", "Light red", "Pink", "Light purple", "Lime", "Yellow", "Cyan", "Red", "Purple",
        };

        public static readonly string[] Examples =
        {
            "Copper gear, basic items", "Iron & Silver gear", "Gold gear, early bosses", "Hellstone, Dungeon",
            "Early Hardmode (Cobalt)", "Hallowed, mech bosses", "Chlorophyte", "After Plantera",
            "Golem, Martians", "Lunar fragments", "Lunar gear", "After Moon Lord (Zenith)",
        };

        const int BarHeight = 16;
        public int Value = 1;
        public Action<int> OnChanged;
        bool dragging, wasDown;

        public RaritySlider(float width)
        {
            Width.Set(width, 0);
            Height.Set(34, 0);
        }

        Rectangle Bar()
        {
            CalculatedStyle d = GetDimensions();
            return new Rectangle((int)d.X, (int)d.Y + 2, (int)d.Width, BarHeight);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            bool down = Main.mouseLeft;
            bool pressed = down && !wasDown;
            wasDown = down;
            if (pressed && Bar().Contains(Main.MouseScreen.ToPoint()))
                dragging = true;
            if (!down)
                dragging = false;

            if (dragging)
            {
                Main.LocalPlayer.mouseInterface = true;
                Rectangle bar = Bar();
                int v = Math.Clamp((int)((Main.MouseScreen.X - bar.X) / bar.Width * Colors.Length), 0, Colors.Length - 1);
                if (v != Value)
                {
                    Value = v;
                    OnChanged?.Invoke(v);
                }
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            Rectangle bar = Bar();
            int n = Colors.Length;
            for (int i = 0; i < n; i++)
            {
                int x0 = bar.X + i * bar.Width / n, x1 = bar.X + (i + 1) * bar.Width / n;
                var cell = new Rectangle(x0 + 1, bar.Y, x1 - x0 - 2, bar.Height);
                spriteBatch.Draw(px, cell, Colors[i] * (i == Value ? 1f : 0.55f));
                if (i == Value)
                    IconDraw.Outline(spriteBatch, new Rectangle(cell.X - 2, cell.Y - 2, cell.Width + 4, cell.Height + 4), Color.White, 2);
            }

            int v = Math.Clamp(Value, 0, n - 1);
            Utils.DrawBorderString(spriteBatch, $"{v} · {Names[v]}: {Examples[v]}", new Vector2(bar.X, bar.Bottom + 2), Colors[v], 0.62f);
        }
    }
}
