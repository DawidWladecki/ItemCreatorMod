using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>
    /// Share a pack with other players: either as a pack file (send it anywhere, they press Import), or as a mod
    /// they subscribe to on the Steam Workshop. The mod is made for you; tModLoader builds and uploads it.
    /// </summary>
    public class PublishState : UIState
    {
        UIPanel root;
        UITextPanel<string> packBtn;
        UIInput nameBox, authorBox, versionBox, descBox;
        UIText internalText, status;
        UIElement stepsHost;
        string pack = PackStore.DefaultPack;
        string iconPath = "";
        SpritePainter painter;
        IconPreview iconPreview;
        string lastName;
        bool built;

        public override void OnInitialize() => Build();

        public void Open(string packName)
        {
            Build();
            pack = PackStore.Find(packName) != null && PackStore.CountItems(packName) > 0 ? PackStore.Find(packName).Name : FirstPackWithItems() ?? PackStore.DefaultPack;
            ShowPack();
            nameBox.Text = pack == PackStore.DefaultPack ? "" : pack;
            if (authorBox.Text.Length == 0 && !Main.gameMenu)
                authorBox.Text = Main.LocalPlayer?.name ?? "";
            descBox.Text = "";
            SetIcon("");
            ClosePainter();
            lastName = null;
            stepsHost.RemoveAllChildren();
            AddStep("Fill in the details and press \"Make mod\".", 0);
            SetStatus("");
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (root != null && root.ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            // Show the mod's internal name as the name is typed, and suggest the next version when updating.
            if (built && nameBox.Text != lastName)
            {
                lastName = nameBox.Text;
                string id = PackPublisher.InternalName(nameBox.Text);
                string folder = id.Length >= 3 ? PackPublisher.FolderFor(id) : null;
                Version old = folder != null && PackPublisher.IsOurs(folder) ? PackPublisher.ExistingVersion(folder) : null;
                if (id.Length < 3)
                    internalText.SetText("Mod name (no spaces): -");
                else if (old != null)
                {
                    internalText.SetText($"Mod name: {id}  (updates your mod, was v{old})");
                    versionBox.Text = new Version(old.Major, Math.Max(0, old.Minor) + 1).ToString();
                }
                else
                {
                    internalText.SetText($"Mod name (no spaces): {id}");
                    if (versionBox.Text.Length == 0) versionBox.Text = "1.0";
                }
            }
        }

        void Build()
        {
            if (built) return;
            built = true;

            root = new UIPanel();
            root.Width.Set(640, 0);
            root.Height.Set(590, 0);
            root.HAlign = 0.5f;
            root.VAlign = 0.5f;
            root.SetPadding(0);
            root.BackgroundColor = new Color(25, 35, 75) * 0.95f;
            Append(root);

            AddText(root, "Share a pack", 20, 14, 1.2f);
            UIHelpers.MakeButton(root, "Back", 530, 10, 90, () => ModContent.GetInstance<UISystem>().OpenPackState());

            AddText(root, "Pack", 20, 58, 0.85f);
            packBtn = UIHelpers.MakeButton(root, "", 130, 52, 300, () => CyclePack(1));
            packBtn.OnRightClick += (_, _) => CyclePack(-1);
            Hints.Attach(packBtn, "The pack to share, with every item in it (custom sprites included). Click for the next pack, right-click for the previous one.");

            // --- quick way: a file ---
            AddText(root, "Quick: send a file", 20, 100, 0.95f);
            AddText(root, "Makes one file you can post on Discord, a forum, anywhere.", 20, 128, 0.75f);
            AddText(root, "Others press Import pack file... in their Item Packs window.", 20, 146, 0.75f);
            Hints.Attach(UIHelpers.MakeButton(root, "Export file", 450, 124, 170, () => SetStatus(PackStore.Export(pack))),
                "Saves the pack as a .json file in your Packs folder (use \"Open packs folder\" in Item Packs to find it).");

            // --- Workshop: a mod ---
            AddText(root, "Workshop: publish as a mod", 20, 184, 0.95f);
            AddText(root, "Players subscribe on the Steam Workshop and get the items automatically.", 20, 212, 0.75f);

            nameBox = AddField("Mod name", 240, "e.g. Frost Weapons Pack", 40,
                "The name players see on the Workshop and in their mod list.");
            internalText = AddText(root, "", 130, 274, 0.75f);
            authorBox = AddField("Author", 298, "Your name", 40, "Shown as the mod's author.");
            versionBox = AddField("Version", 336, "1.0", 12,
                "Like 1.0. When you publish an update, raise it (1.1, 1.2...) or the Workshop won't accept it. It goes up by itself when you remake a mod.");
            descBox = AddField("Description", 374, "What's in the pack? (optional)", 200,
                "A sentence or two for the Workshop page. A note saying it needs Item Creator is added for you.");

            // The mod's icon: the pack's first item unless you pick or paint one.
            AddText(root, "Icon", 530, 240, 0.8f);
            iconPreview = new IconPreview(() => MakeIconPixels());
            iconPreview.Left.Set(530, 0);
            iconPreview.Top.Set(262, 0);
            root.Append(iconPreview);
            Hints.Attach(iconPreview, "The mod's picture on the Workshop and in the mod list (80x80). Without one of your own, the pack's first item is used.");
            Hints.Attach(UIHelpers.MakeButton(root, "Browse...", 520, 348, 100, BrowseIcon),
                "Pick any picture (PNG or JPG). It's fitted into the 80x80 icon.");
            Hints.Attach(UIHelpers.MakeButton(root, "Paint...", 520, 384, 100, OpenPainter),
                "Draw the icon yourself, or start from the pack's first item or a picture and paint over it.");
            Hints.Attach(UIHelpers.MakeButton(root, "Default", 520, 420, 100, () => { SetIcon(""); SetStatus("The icon is the pack's first item again."); }),
                "Go back to using the pack's first item as the icon.");

            Hints.Attach(UIHelpers.MakeButton(root, "Make mod", 130, 414, 160, OnMake),
                "Writes the mod into tModLoader's Mod Sources folder. Then build and publish it from the Workshop menu (steps on the right).");
            Hints.Attach(UIHelpers.MakeButton(root, "Open Mod Sources", 300, 414, 190, OnOpenSources),
                "Opens the folder where tModLoader keeps mods you're making, if you want to look at the files.");

            stepsHost = new UIElement();
            stepsHost.Left.Set(20, 0);
            stepsHost.Top.Set(456, 0);
            stepsHost.Width.Set(600, 0);
            stepsHost.Height.Set(100, 0);
            root.Append(stepsHost);

            status = AddText(root, "", 20, 562, 0.8f);
        }

        UIInput AddField(string label, float y, string placeholder, int max, string hint)
        {
            UIText l = AddText(root, label, 20, y + 6, 0.85f);
            var box = new UIInput(placeholder, false, false, max);
            box.Left.Set(130, 0);
            box.Top.Set(y, 0);
            box.Width.Set(380, 0);
            box.Height.Set(30, 0);
            root.Append(box);
            Hints.Attach(box, hint);
            Hints.RegisterLabel(box, l);
            return box;
        }

        static UIText AddText(UIElement parent, string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            parent.Append(t);
            return t;
        }

        void AddStep(string text, int line) => AddText(stepsHost, text, 0, line * 20, 0.78f);

        static string FirstPackWithItems() => PackStore.Packs.FirstOrDefault(p => PackStore.CountItems(p.Name) > 0)?.Name;

        void CyclePack(int dir)
        {
            List<PackInfo> packs = PackStore.Packs.Where(p => PackStore.CountItems(p.Name) > 0).ToList();
            if (packs.Count == 0) return;
            int i = packs.FindIndex(p => string.Equals(p.Name, pack, StringComparison.OrdinalIgnoreCase));
            pack = packs[((i + dir) % packs.Count + packs.Count) % packs.Count].Name;
            ShowPack();
        }

        void ShowPack()
        {
            int n = PackStore.CountItems(pack);
            UIHelpers.SetButtonText(packBtn, $"{pack} ({n} item{(n == 1 ? "" : "s")})", 300);
            iconPreview?.Invalidate();
        }

        // ---------- icon ----------

        Color[] MakeIconPixels() => PackPublisher.MakeIcon(PackStore.SlotsIn(pack).FirstOrDefault(-1), iconPath);

        void SetIcon(string path)
        {
            iconPath = path ?? "";
            iconPreview?.Invalidate();
        }

        void BrowseIcon()
        {
            if (Main.dedServ) return;
            var dialog = new Terraria.Utilities.FileBrowser.NativeFileDialog();
            var filters = new[] { new Terraria.Utilities.FileBrowser.ExtensionFilter("Image Files", "png", "jpg", "jpeg") };
            string path = dialog.OpenFilePanel("Pick a picture for the mod icon", filters);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            SetIcon(path);
            SetStatus("Icon picked: " + Path.GetFileName(path) + ". It's saved into the mod when you press Make mod.");
        }

        void OpenPainter()
        {
            if (painter == null)
                painter = new SpritePainter(path => { SetIcon(path); SetStatus("Icon painted. It's saved into the mod when you press Make mod."); }, ClosePainter);

            // "Start from: Sprite" starts from the pack's first item.
            painter.ChosenSprite = () =>
            {
                int slot = PackStore.SlotsIn(pack).FirstOrDefault(-1);
                int type = slot >= 0 ? ItemStore.Types[slot] : 0;
                if (type <= 0) return (null, Rectangle.Empty);
                Main.instance.LoadItem(type);
                var tex = Terraria.GameContent.TextureAssets.Item[type].Value;
                return (tex, Main.itemAnimations[type] != null ? Main.itemAnimations[type].GetFrame(tex) : tex.Bounds);
            };
            painter.Open("Icon", iconPath);
            if (!HasChild(painter))
                Append(painter);
        }

        void ClosePainter()
        {
            if (painter != null && HasChild(painter))
                RemoveChild(painter);
        }

        void OnMake()
        {
            if (!PackPublisher.Create(pack, nameBox.Text, authorBox.Text, versionBox.Text, descBox.Text, iconPath, out string message))
            {
                SetStatus(message);
                return;
            }
            lastName = null;   // refresh the "updates your mod" note
            string id = PackPublisher.InternalName(nameBox.Text);
            stepsHost.RemoveAllChildren();
            AddStep("Done! To put it on the Workshop:", 0);
            AddStep("1. Go to the main menu, then Workshop > Develop Mods.", 1);
            AddStep($"2. Find \"{nameBox.Text.Trim()}\" and press Build (wait for it to finish).", 2);
            AddStep("3. Press Publish. Players who subscribe get Item Creator too, and the items", 3);
            AddStep($"    appear for them in the pack \"{pack}\". To update: change items, Make mod, Build, Publish.", 4);
            SetStatus(message + $" Saved in Mod Sources/{id}.");
        }

        void OnOpenSources()
        {
            try
            {
                Directory.CreateDirectory(PackPublisher.ModSourcesFolder);
                Utils.OpenFolder(PackPublisher.ModSourcesFolder);
            }
            catch (Exception e)
            {
                SetStatus("Could not open the folder: " + e.Message);
            }
        }

        void SetStatus(string text) => status?.SetText(text);
    }

    /// <summary>Shows the mod icon exactly as it will be saved (80x80).</summary>
    public class IconPreview : UIElement
    {
        readonly Func<Color[]> make;
        Microsoft.Xna.Framework.Graphics.Texture2D tex;
        bool dirty = true;

        public IconPreview(Func<Color[]> make)
        {
            this.make = make;
            Width.Set(PackPublisher.IconSize, 0);
            Height.Set(PackPublisher.IconSize, 0);
        }

        public void Invalidate() => dirty = true;

        protected override void DrawSelf(Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch)
        {
            if (dirty)
            {
                dirty = false;
                try
                {
                    tex ??= new Microsoft.Xna.Framework.Graphics.Texture2D(Main.graphics.GraphicsDevice, PackPublisher.IconSize, PackPublisher.IconSize);
                    tex.SetData(make());
                }
                catch
                {
                    tex = null;
                }
            }
            CalculatedStyle d = GetDimensions();
            if (tex != null)
                spriteBatch.Draw(tex, new Vector2(d.X, d.Y), Color.White);
            IconDraw.Outline(spriteBatch, new Rectangle((int)d.X - 1, (int)d.Y - 1, (int)d.Width + 2, (int)d.Height + 2), Color.White * 0.6f, 1);
        }
    }
}
