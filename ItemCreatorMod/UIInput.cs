using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;

namespace ItemCreatorMod
{
    /// <summary>A click-to-focus text box built on UIPanel (tModLoader has no stock one).</summary>
    public class UIInput : UIPanel
    {
        public string Text = "";
        public string Placeholder;
        public bool Numeric;
        public bool AllowDecimal;
        /// <summary>Numeric boxes only: allow a leading minus sign.</summary>
        public bool AllowNegative { get; set; }
        public int MaxLength;
        public bool Focused { get; private set; }

        static UIInput current;

        public UIInput(string placeholder, bool numeric = false, bool allowDecimal = false, int maxLength = 40)
        {
            Placeholder = placeholder;
            Numeric = numeric;
            AllowDecimal = allowDecimal;
            MaxLength = maxLength;
            SetPadding(6);
            BackgroundColor = new Color(20, 28, 60) * 0.9f;

            // Focus on press as well as on click, so it feels responsive.
            OnLeftMouseDown += (_, _) => Focus();
            OnLeftClick += (_, _) => Focus();
        }

        void Focus()
        {
            if (current != null && current != this)
                current.Focused = false;
            current = this;
            Focused = true;
        }

        public void Unfocus()
        {
            Focused = false;
            if (current == this)
                current = null;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            // Pressing the mouse anywhere outside the box drops focus.
            if (Focused && Main.mouseLeft && Main.mouseLeftRelease && !ContainsPoint(Main.MouseScreen))
                Unfocus();
        }

        static bool JustPressed(Keys key) => Main.keyState.IsKeyDown(key) && !Main.oldKeyState.IsKeyDown(key);

        string Filter(string s)
        {
            if (!Numeric)
                return s;

            var chars = new System.Text.StringBuilder();
            bool dot = false;
            foreach (char c in s)
            {
                if (AllowNegative && c == '-' && chars.Length == 0)
                    chars.Append(c);
                else if (char.IsDigit(c))
                    chars.Append(c);
                else if (AllowDecimal && c == '.' && !dot)
                {
                    dot = true;
                    chars.Append(c);
                }
            }
            return chars.ToString();
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            // Reading keyboard text in the draw step is how vanilla's own text fields do it.
            if (Focused)
            {
                PlayerInput.WritingText = true;
                Main.instance.HandleIME();

                string typed = Main.GetInputText(Text);
                if (typed != Text)
                {
                    typed = Filter(typed);
                    Text = typed.Length > MaxLength ? typed.Substring(0, MaxLength) : typed;
                }

                if (JustPressed(Keys.Enter) || JustPressed(Keys.Escape))
                    Unfocus();
            }

            BorderColor = Focused ? Color.Gold : Color.Black;
            base.DrawSelf(spriteBatch);

            bool empty = Text.Length == 0 && !Focused;
            string shown = empty ? Placeholder : Text;

            if (shown.Length > 26)
                shown = shown.Substring(shown.Length - 26);

            if (Focused && (int)(Main.GlobalTimeWrappedHourly * 2) % 2 == 0)
                shown += "|";

            Vector2 pos = GetInnerDimensions().Position();
            Utils.DrawBorderString(spriteBatch, shown, pos + new Vector2(0, 1), empty ? Color.Gray : Color.White, 0.8f);
        }
    }
}
