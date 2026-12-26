using System;
using Microsoft.Xna.Framework;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>Small shared helpers so the creator window and the painter build buttons the same way.</summary>
    public static class UIHelpers
    {
        public static UITextPanel<string> MakeButton(UIElement parent, string text, float x, float y, float width, Action onClick)
        {
            var btn = new UITextPanel<string>(text, 0.85f);
            btn.SetPadding(0);
            btn.PaddingTop = 7;
            btn.Left.Set(x, 0);
            btn.Top.Set(y, 0);
            btn.Width.Set(width, 0);
            btn.Height.Set(30, 0);

            Color normal = new Color(63, 82, 151) * 0.85f;
            Color hover = new Color(90, 115, 200);
            btn.BackgroundColor = normal;
            btn.OnMouseOver += (_, _) => btn.BackgroundColor = hover;
            btn.OnMouseOut += (_, _) => btn.BackgroundColor = normal;
            btn.OnLeftClick += (_, _) =>
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                onClick();
            };

            parent.Append(btn);
            return btn;
        }

        /// <summary>SetText auto-sizes a UITextPanel, so restore our fixed size afterwards.</summary>
        public static void SetButtonText(UITextPanel<string> btn, string text, float width)
        {
            btn.SetText(text);
            btn.Width.Set(width, 0);
            btn.Height.Set(30, 0);
        }
    }
}
