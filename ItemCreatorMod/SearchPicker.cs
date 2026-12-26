using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>
    /// A search box with a dropdown, like the sprite and sound searches: click it to see options, type to narrow
    /// them down, click one to pick it. Call Update every frame, and append the dropdown (List) after everything
    /// it may cover so it draws on top.
    /// </summary>
    public class SearchPicker
    {
        public readonly UIInput Box;
        public readonly SuggestionList List;

        readonly Func<string, List<BossEntry>> search;
        readonly Action<BossEntry> onPick;
        readonly float listWidth, boxY;
        readonly bool above;
        string lastText;

        public SearchPicker(UIElement parent, float x, float y, float boxWidth, string placeholder,
            float listX, float listWidth, bool above, Func<string, List<BossEntry>> search, Action<BossEntry> onPick,
            Action<SpriteBatch, BossEntry, Vector2, float> drawIcon = null)
        {
            this.search = search;
            this.onPick = onPick;
            this.listWidth = listWidth;
            this.above = above;
            boxY = y;

            Box = new UIInput(placeholder, false, false, 40);
            Box.Left.Set(x, 0);
            Box.Top.Set(y, 0);
            Box.Width.Set(boxWidth, 0);
            Box.Height.Set(30, 0);
            parent.Append(Box);

            List = new SuggestionList();
            List.Left.Set(listX, 0);
            List.DrawIcon = drawIcon ?? ((sb, e, c, s) => { });
            List.OnPick = Pick;
        }

        void Pick(BossEntry entry)
        {
            Box.Text = "";
            Box.Unfocus();
            Hide();
            onPick?.Invoke(entry);
        }

        void Hide()
        {
            if (List.Entries.Count > 0)
                Show(new List<BossEntry>());
            lastText = null;
        }

        void Show(List<BossEntry> entries)
        {
            if (above) List.SetEntries(entries, listWidth, boxY - 2);
            else List.SetEntriesBelow(entries, listWidth, boxY + 32);
        }

        public void Update()
        {
            // Open while the box is being typed in (even empty, so the options can be browsed) or the list is hovered.
            bool open = Box.Focused || (List.Entries.Count > 0 && List.IsMouseHovering);
            if (!open)
            {
                Hide();
                return;
            }
            string text = Box.Text.Trim();
            if (text == lastText) return;
            lastText = text;
            Show(search(text));
        }

        /// <summary>True when every typed word appears in the text (case ignored). Nothing typed matches everything.</summary>
        public static bool Matches(string query, string text)
        {
            string hay = (text ?? "").ToLowerInvariant();
            return (query ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).All(hay.Contains);
        }

        /// <summary>
        /// Armour and accessory stats, searchable by name or by what they do ("jump", "fly", "dash", "damage"...).
        /// Type is the stat's index; the grey detail says what it does.
        /// </summary>
        public static List<BossEntry> SearchStats(string query, int max = 10)
        {
            var list = new List<BossEntry>();
            for (int i = 0; i < ArmorStats.Count && list.Count < max; i++)
            {
                string what = ArmorStats.Describe(new StatBonus { Stat = i, Amount = 10f });
                if (Matches(query, ArmorStats.Names[i] + " " + what))
                    list.Add(new BossEntry { Type = i, Name = ArmorStats.Names[i], Detail = ArmorStats.IsSwitch(i) ? what : "" });
            }
            return list;
        }
    }
}
