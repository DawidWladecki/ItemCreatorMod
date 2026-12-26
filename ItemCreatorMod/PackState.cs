using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;
using Terraria.Utilities.FileBrowser;

namespace ItemCreatorMod
{
    /// <summary>
    /// Manage item packs: switch packs on or off, choose which one the creator window shows,
    /// create, delete, and export or import pack files to share.
    /// </summary>
    public class PackState : UIState
    {
        const int RowsPerPage = 8;

        UIPanel root;
        UIElement listHost;
        UIInput newNameBox;
        UIText status, pageText;
        int page;
        string confirmDelete;
        bool built;

        public override void OnInitialize() => Build();

        public void Open()
        {
            Build();
            page = 0;
            confirmDelete = null;
            newNameBox.Text = "";
            SetStatus("A pack that is off removes its items from the game. Nothing is deleted.");
            RefreshList();
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;
        }

        // ---------- layout ----------

        void Build()
        {
            if (built) return;
            built = true;

            root = new UIPanel();
            root.Width.Set(600, 0);
            root.Height.Set(570, 0);
            root.HAlign = 0.5f;
            root.VAlign = 0.5f;
            root.SetPadding(0);
            root.BackgroundColor = new Color(25, 35, 75) * 0.95f;
            Append(root);

            AddText("Item Packs", 20, 14, 1.2f);
            AddText("Turn packs on or off to choose which of your items are in the game.", 20, 48, 0.8f);
            AddText("* = from a Workshop mod (updates when the mod does).", 20, 66, 0.7f);
            UIHelpers.MakeButton(root, "Done", 490, 10, 90, () => Terraria.ModLoader.ModContent.GetInstance<UISystem>().ReturnToCreator());

            listHost = new UIElement();
            listHost.Left.Set(20, 0);
            listHost.Top.Set(84, 0);
            listHost.Width.Set(560, 0);
            listHost.Height.Set(320, 0);
            root.Append(listHost);

            UIHelpers.MakeButton(root, "<", 20, 408, 40, () => { page--; RefreshList(); });
            UIHelpers.MakeButton(root, ">", 66, 408, 40, () => { page++; RefreshList(); });
            pageText = AddText("", 116, 414, 0.8f);
            Hints.Attach(UIHelpers.MakeButton(root, "Remove duplicates", 390, 408, 190, OnRemoveDuplicates),
                "Deletes items that are exact copies of another item (same settings and pictures), e.g. after importing the same pack twice. The first copy is kept.");

            AddText("New pack", 20, 458, 0.85f);
            newNameBox = new UIInput("Pack name", false, false, PackStore.MaxNameLength);
            newNameBox.Left.Set(110, 0);
            newNameBox.Top.Set(452, 0);
            newNameBox.Width.Set(250, 0);
            newNameBox.Height.Set(30, 0);
            root.Append(newNameBox);
            UIHelpers.MakeButton(root, "Create pack", 370, 452, 140, OnCreate);

            Hints.Attach(UIHelpers.MakeButton(root, "Import pack file...", 20, 492, 180, OnImport),
                "Add a pack someone sent you (a .json pack file). Its items go into a new pack.");
            Hints.Attach(UIHelpers.MakeButton(root, "Open packs folder", 206, 492, 180, OnOpenFolder),
                "Opens the folder where exported pack files are saved.");
            Hints.Attach(UIHelpers.MakeButton(root, "Share / Publish...", 392, 492, 188,
                () => Terraria.ModLoader.ModContent.GetInstance<UISystem>().OpenPublishState(PackStore.Viewing)),
                "Share a pack with other players: as a file, or published on the Steam Workshop as a mod they can subscribe to.");

            status = AddText("", 20, 534, 0.8f);
        }

        UIText AddText(string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            root.Append(t);
            return t;
        }

        // ---------- pack list ----------

        void RefreshList()
        {
            listHost.RemoveAllChildren();

            var packs = PackStore.Packs;
            int pages = Math.Max(1, (packs.Count + RowsPerPage - 1) / RowsPerPage);
            page = Math.Clamp(page, 0, pages - 1);
            pageText.SetText($"Page {page + 1}/{pages}  ({packs.Count} packs)");

            for (int row = 0; row < RowsPerPage; row++)
            {
                int idx = page * RowsPerPage + row;
                if (idx >= packs.Count) break;

                PackInfo pack = packs[idx];
                string name = pack.Name;
                float y = row * 40;

                bool viewing = string.Equals(name, PackStore.Viewing, StringComparison.OrdinalIgnoreCase);
                int count = PackStore.CountItems(name);

                var label = new UIText((viewing ? "> " : "") + Truncate(name, 16) + $" ({count})" + (string.IsNullOrEmpty(pack.Source) ? "" : " *"), 0.85f);
                label.Left.Set(0, 0);
                label.Top.Set(y + 7, 0);
                if (!pack.Active)
                    label.TextColor = Color.Gray;
                listHost.Append(label);

                // Deleting: ask what happens to the items instead of showing the usual buttons.
                if (confirmDelete == name)
                {
                    Hints.Attach(UIHelpers.MakeButton(listHost, "Delete items too", 250, y, 150, () => DoDelete(name, true)),
                        $"Deletes the pack and its {count} item(s). Use this to undo an import.");
                    Hints.Attach(UIHelpers.MakeButton(listHost, "Keep items", 405, y, 95, () => DoDelete(name, false)),
                        "Deletes only the pack. Its items move to the Default pack.");
                    UIHelpers.MakeButton(listHost, "X", 505, y, 35, () => { confirmDelete = null; SetStatus("Not deleted."); RefreshList(); });
                    continue;
                }

                var toggle = UIHelpers.MakeButton(listHost, pack.Active ? "ON" : "OFF", 250, y, 60, () =>
                {
                    confirmDelete = null;
                    PackStore.SetActive(name, !pack.Active);
                    SetStatus(pack.Active
                        ? $"\"{name}\" is on: its items are back in the game."
                        : $"\"{name}\" is off: its items are removed from the game.");
                    RefreshList();
                });
                toggle.BorderColor = pack.Active ? Color.LimeGreen : Color.Firebrick;

                UIHelpers.MakeButton(listHost, viewing ? "Using" : "Use", 315, y, 55, () =>
                {
                    confirmDelete = null;
                    PackStore.Viewing = name;
                    SetStatus($"The creator window now shows \"{name}\". New items are saved into it.");
                    RefreshList();
                });

                UIHelpers.MakeButton(listHost, "Export", 375, y, 80, () =>
                {
                    confirmDelete = null;
                    SetStatus(PackStore.Export(name));
                });

                if (!string.Equals(name, PackStore.DefaultPack, StringComparison.OrdinalIgnoreCase))
                    UIHelpers.MakeButton(listHost, "Delete", 460, y, 80, () => OnDelete(name));
            }
        }

        // ---------- actions ----------

        void OnCreate()
        {
            confirmDelete = null;
            string name = PackStore.Create(newNameBox.Text, out string error);
            if (name == null)
            {
                SetStatus(error);
                return;
            }

            PackStore.Viewing = name;
            newNameBox.Text = "";
            page = (PackStore.Packs.Count - 1) / RowsPerPage;
            SetStatus($"Created pack \"{name}\". New items will be saved into it.");
            RefreshList();
        }

        void OnDelete(string name)
        {
            confirmDelete = name;
            SetStatus($"Delete \"{name}\": delete its items too, or keep them (they move to Default)?");
            RefreshList();
        }

        void DoDelete(string name, bool deleteItems)
        {
            confirmDelete = null;
            int n = PackStore.Delete(name, deleteItems);
            SetStatus(n < 0 ? "That pack can't be deleted."
                : deleteItems ? $"Deleted \"{name}\" and its {n} item(s)."
                : $"Deleted \"{name}\". {n} item(s) moved to Default.");
            RefreshList();
        }

        void OnRemoveDuplicates()
        {
            confirmDelete = null;
            int n = PackStore.RemoveDuplicates();
            SetStatus(n == 0 ? "No duplicate items found." : $"Removed {n} duplicate item(s). The first copy of each is kept.");
            RefreshList();
        }

        void OnImport()
        {
            confirmDelete = null;
            if (Main.dedServ) return;

            var dialog = new NativeFileDialog();
            var filters = new[] { new ExtensionFilter("Item pack", "json") };
            string path = dialog.OpenFilePanel("Import an item pack", filters);
            if (string.IsNullOrEmpty(path))
                return;

            string name = PackStore.Import(path, out string message);
            if (name != null)
            {
                PackStore.Viewing = name;
                page = (PackStore.Packs.Count - 1) / RowsPerPage;
            }
            SetStatus(message);
            RefreshList();
        }

        void OnOpenFolder()
        {
            confirmDelete = null;
            try
            {
                Directory.CreateDirectory(PackStore.ExportFolder);
                Utils.OpenFolder(PackStore.ExportFolder);
            }
            catch (Exception e)
            {
                SetStatus("Could not open the folder: " + e.Message);
            }
        }

        static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 1) + "..";

        void SetStatus(string text) => status?.SetText(text);
    }
}
