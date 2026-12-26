using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;
using Terraria.Utilities.FileBrowser;

namespace ItemCreatorMod
{
    public enum PaintTool { Pencil, Eraser, Fill, Picker }

    /// <summary>The pixel grid you draw on. Left click uses the chosen tool, right click erases.</summary>
    public class PixelCanvas : UIElement
    {
        const int AreaSize = 360;   // the grid always fits in a 360x360 box

        public int W { get; private set; }
        public int H { get; private set; }
        public Color[] Pixels { get; private set; } = new Color[1];
        public int Cell { get; private set; } = 8;
        public Color Current = Color.Black;
        public PaintTool Tool = PaintTool.Pencil;
        public Action<Color> OnPicked;

        readonly List<Color[]> undo = new List<Color[]>();
        bool stroking;
        int strokeButton;           // 0 = left, 1 = right
        Point lastCell = new Point(-1, -1);

        public void Init(int w, int h, Color[] data)
        {
            W = w;
            H = h;
            Pixels = data ?? new Color[w * h];
            undo.Clear();
            Cell = Math.Max(3, AreaSize / Math.Max(w, h));
            Width.Set(W * Cell, 0);
            Height.Set(H * Cell, 0);
            Recalculate();
        }

        /// <summary>Replaces the picture with new pixels (and size), keeping undo so the load can be undone.</summary>
        public void LoadPixels(int w, int h, Color[] data)
        {
            // Undo restores pixels at the current size, so history is only kept when the size stays the same.
            bool sameSize = W == w && H == h;
            var history = sameSize ? new List<Color[]>(undo) : new List<Color[]>();
            Color[] old = Pixels;
            Init(w, h, data);
            undo.AddRange(history);
            if (sameSize && old != null)
                undo.Add(old);
        }

        /// <summary>Changes the canvas size, keeping whatever pixels still fit (anchored top-left).</summary>
        public void Resize(int nw, int nh)
        {
            var n = new Color[nw * nh];
            for (int y = 0; y < Math.Min(H, nh); y++)
                for (int x = 0; x < Math.Min(W, nw); x++)
                    n[y * nw + x] = Pixels[y * W + x];
            Init(nw, nh, n);
        }

        public bool IsEmpty()
        {
            foreach (Color c in Pixels)
                if (c.A > 0)
                    return false;
            return true;
        }

        public void Clear()
        {
            PushUndo();
            Array.Clear(Pixels, 0, Pixels.Length);
        }

        public void Undo()
        {
            if (undo.Count == 0)
                return;
            Pixels = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
        }

        void PushUndo()
        {
            undo.Add((Color[])Pixels.Clone());
            if (undo.Count > 40)
                undo.RemoveAt(0);
        }

        bool TryGetCell(Vector2 mouse, out Point cell)
        {
            CalculatedStyle d = GetDimensions();
            int cx = (int)Math.Floor((mouse.X - d.X) / Cell);
            int cy = (int)Math.Floor((mouse.Y - d.Y) / Cell);
            cell = new Point(cx, cy);
            return cx >= 0 && cy >= 0 && cx < W && cy < H;
        }

        public override void LeftMouseDown(UIMouseEvent evt)
        {
            base.LeftMouseDown(evt);
            Begin(0);
        }

        public override void RightMouseDown(UIMouseEvent evt)
        {
            base.RightMouseDown(evt);
            Begin(1);
        }

        void Begin(int button)
        {
            stroking = true;
            strokeButton = button;
            lastCell = new Point(-1, -1);

            PaintTool t = button == 1 ? PaintTool.Eraser : Tool;
            if (t != PaintTool.Picker)
                PushUndo();

            ApplyAt(Main.MouseScreen, true);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            if (!stroking)
                return;

            bool down = strokeButton == 0 ? Main.mouseLeft : Main.mouseRight;
            if (!down)
            {
                stroking = false;
                return;
            }

            ApplyAt(Main.MouseScreen, false);
        }

        void ApplyAt(Vector2 mouse, bool first)
        {
            if (!TryGetCell(mouse, out Point p))
            {
                lastCell = new Point(-1, -1);
                return;
            }

            PaintTool t = strokeButton == 1 ? PaintTool.Eraser : Tool;
            switch (t)
            {
                case PaintTool.Pencil:
                case PaintTool.Eraser:
                    Color c = t == PaintTool.Eraser ? Color.Transparent : Current;
                    if (lastCell.X < 0)
                        Set(p.X, p.Y, c);
                    else
                        Line(lastCell, p, c);
                    lastCell = p;
                    break;

                case PaintTool.Fill:
                    if (first)
                        FloodFill(p, Current);
                    break;

                case PaintTool.Picker:
                    Color picked = Pixels[p.Y * W + p.X];
                    if (picked.A > 0)
                    {
                        Current = picked;
                        OnPicked?.Invoke(picked);
                    }
                    break;
            }
        }

        void Set(int x, int y, Color c)
        {
            if (x >= 0 && y >= 0 && x < W && y < H)
                Pixels[y * W + x] = c;
        }

        void Line(Point a, Point b, Color c)
        {
            int x0 = a.X, y0 = a.Y, x1 = b.X, y1 = b.Y;
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            while (true)
            {
                Set(x0, y0, c);
                if (x0 == x1 && y0 == y1)
                    break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        void FloodFill(Point start, Color replacement)
        {
            Color target = Pixels[start.Y * W + start.X];
            if (target == replacement)
                return;

            var stack = new Stack<Point>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                Point q = stack.Pop();
                if (q.X < 0 || q.Y < 0 || q.X >= W || q.Y >= H)
                    continue;

                int i = q.Y * W + q.X;
                if (Pixels[i] != target)
                    continue;

                Pixels[i] = replacement;
                stack.Push(new Point(q.X + 1, q.Y));
                stack.Push(new Point(q.X - 1, q.Y));
                stack.Push(new Point(q.X, q.Y + 1));
                stack.Push(new Point(q.X, q.Y - 1));
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetDimensions();
            var full = new Rectangle((int)d.X, (int)d.Y, W * Cell, H * Cell);

            spriteBatch.Draw(px, full, new Color(15, 15, 25));

            int gap = Cell >= 6 ? 1 : 0;
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    var r = new Rectangle(full.X + x * Cell, full.Y + y * Cell, Cell - gap, Cell - gap);
                    spriteBatch.Draw(px, r, ((x + y) & 1) == 0 ? new Color(70, 70, 85) : new Color(55, 55, 68));

                    Color c = Pixels[y * W + x];
                    if (c.A > 0)
                        spriteBatch.Draw(px, r, c);
                }
            }

            if (TryGetCell(Main.MouseScreen, out Point hover))
            {
                var r = new Rectangle(full.X + hover.X * Cell, full.Y + hover.Y * Cell, Cell, Cell);
                spriteBatch.Draw(px, new Rectangle(r.X, r.Y, r.Width, 1), Color.Gold);
                spriteBatch.Draw(px, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), Color.Gold);
                spriteBatch.Draw(px, new Rectangle(r.X, r.Y, 1, r.Height), Color.Gold);
                spriteBatch.Draw(px, new Rectangle(r.Right - 1, r.Y, 1, r.Height), Color.Gold);
            }
        }
    }

    /// <summary>Shows the canvas at a chosen zoom, so you can judge the real in-game size.</summary>
    public class PixelPreview : UIPanel
    {
        readonly PixelCanvas canvas;
        readonly Func<int> zoom;

        public PixelPreview(PixelCanvas canvas, Func<int> zoom)
        {
            this.canvas = canvas;
            this.zoom = zoom;
            SetPadding(0);
            BackgroundColor = new Color(40, 55, 105) * 0.9f;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);

            Texture2D px = TextureAssets.MagicPixel.Value;
            CalculatedStyle d = GetInnerDimensions();
            int z = Math.Max(1, zoom());
            int w = canvas.W * z, h = canvas.H * z;
            int ox = (int)(d.X + (d.Width - w) / 2f);
            int oy = (int)(d.Y + (d.Height - h) / 2f);

            for (int y = 0; y < canvas.H; y++)
            {
                for (int x = 0; x < canvas.W; x++)
                {
                    Color c = canvas.Pixels[y * canvas.W + x];
                    if (c.A > 0)
                        spriteBatch.Draw(px, new Rectangle(ox + x * z, oy + y * z, z, z), c);
                }
            }
        }
    }

    /// <summary>The in-game paint window. Sizes follow the item type so no scaling is needed.</summary>
    public class SpritePainter : UIPanel
    {
        static readonly Color[] Palette =
        {
            new Color(0, 0, 0),       new Color(50, 50, 60),    new Color(110, 110, 120), new Color(170, 170, 180),
            new Color(255, 255, 255), new Color(110, 70, 40),   new Color(190, 140, 90),  new Color(240, 190, 40),
            new Color(120, 20, 30),   new Color(210, 40, 50),   new Color(240, 120, 30),  new Color(250, 230, 80),
            new Color(150, 220, 60),  new Color(40, 160, 70),   new Color(20, 90, 50),    new Color(30, 170, 170),
            new Color(90, 220, 240),  new Color(80, 150, 240),  new Color(40, 80, 200),   new Color(25, 35, 120),
            new Color(120, 50, 170),  new Color(200, 60, 170),  new Color(240, 130, 180), new Color(250, 190, 200),
            new Color(200, 210, 220), new Color(150, 165, 180), new Color(100, 115, 135), new Color(70, 80, 100),
            new Color(255, 215, 150), new Color(160, 100, 60),  new Color(90, 55, 35),    new Color(60, 35, 25),
        };

        readonly Action<string> onSaved;
        readonly Action onClose;

        PixelCanvas canvas;
        UIInput rBox, gBox, bBox;
        UIPanel currentSwatch;
        readonly List<UIPanel> swatches = new List<UIPanel>();
        readonly UITextPanel<string>[] toolButtons = new UITextPanel<string>[4];
        UITextPanel<string> sizeBtn;
        UIText infoText, statusText;

        string kind = "Sword";
        int[] sizes = { 32, 40, 48, 64 };

        /// <summary>The largest picture the painter edits; bigger images are shrunk to fit.</summary>
        public const int MaxSide = 64;
        int maxSide = MaxSide;   // 80 for mod icons

        /// <summary>
        /// Set by whoever opens the painter: the sprite currently chosen there (texture and frame), for "Start from:
        /// Sprite". Null, or returning a null texture, means nothing is chosen.
        /// </summary>
        public Func<(Texture2D Texture, Rectangle Frame)> ChosenSprite;
        int sizeIndex = 1;

        public SpritePainter(Action<string> onSaved, Action onClose)
        {
            this.onSaved = onSaved;
            this.onClose = onClose;

            Width.Set(740, 0);
            Height.Set(500, 0);
            HAlign = 0.5f;
            VAlign = 0.5f;
            SetPadding(0);
            BackgroundColor = new Color(30, 42, 92) * 0.98f;

            AddText("Sprite Painter", 20, 14, 1.2f);
            infoText = AddText("", 20, 40, 0.75f);

            canvas = new PixelCanvas();
            canvas.Left.Set(20, 0);
            canvas.Top.Set(66, 0);
            canvas.OnPicked = c => SetColor(c);
            Append(canvas);

            AddText("Left-click: paint    Right-click: erase", 20, 436, 0.75f);
            statusText = AddText("", 20, 462, 0.8f);

            // Tools
            string[] toolNames = { "Pencil", "Eraser", "Fill", "Pick" };
            for (int i = 0; i < 4; i++)
            {
                var tool = (PaintTool)i;
                toolButtons[i] = UIHelpers.MakeButton(this, toolNames[i], 410 + i * 75, 66, 70, () => SelectTool(tool));
            }

            // Palette
            for (int i = 0; i < Palette.Length; i++)
            {
                Color c = Palette[i];
                var sw = new UIPanel();
                sw.SetPadding(0);
                sw.Left.Set(410 + (i % 8) * 26, 0);
                sw.Top.Set(106 + (i / 8) * 26, 0);
                sw.Width.Set(24, 0);
                sw.Height.Set(24, 0);
                sw.BackgroundColor = c;
                sw.BorderColor = Color.Black;
                sw.OnLeftClick += (_, _) => SetColor(c);
                Append(sw);
                swatches.Add(sw);
            }

            // Custom colour
            AddText("RGB", 410, 228, 0.85f);
            rBox = MakeColorBox(450);
            gBox = MakeColorBox(515);
            bBox = MakeColorBox(580);

            currentSwatch = new UIPanel();
            currentSwatch.SetPadding(0);
            currentSwatch.Left.Set(650, 0);
            currentSwatch.Top.Set(222, 0);
            currentSwatch.Width.Set(70, 0);
            currentSwatch.Height.Set(30, 0);
            currentSwatch.BorderColor = Color.White;
            Append(currentSwatch);

            // Previews
            AddText("Actual size", 410, 262, 0.7f);
            AddText("Zoomed", 510, 262, 0.7f);

            var small = new PixelPreview(canvas, () => 1);
            small.Left.Set(410, 0);
            small.Top.Set(282, 0);
            small.Width.Set(90, 0);
            small.Height.Set(90, 0);
            Append(small);

            var big = new PixelPreview(canvas, () => Math.Max(1, 120 / Math.Max(canvas.W, canvas.H)));
            big.Left.Set(510, 0);
            big.Top.Set(282, 0);
            big.Width.Set(130, 0);
            big.Height.Set(130, 0);
            Append(big);

            // Start from an existing picture
            AddText("Start from", 650, 262, 0.7f);
            UIHelpers.MakeButton(this, "Sprite", 650, 282, 80, StartFromChosen);
            UIHelpers.MakeButton(this, "PNG...", 650, 318, 80, StartFromFile);
            AddText("Paint over", 650, 356, 0.65f);
            AddText("it, then", 650, 372, 0.65f);
            AddText("Save.", 650, 388, 0.65f);

            // Actions
            UIHelpers.MakeButton(this, "Undo", 410, 420, 90, () => canvas.Undo());
            UIHelpers.MakeButton(this, "Clear", 505, 420, 90, () => canvas.Clear());
            sizeBtn = UIHelpers.MakeButton(this, "Size", 600, 420, 125, CycleSize);

            UIHelpers.MakeButton(this, "Save sprite", 410, 458, 200, Save);
            UIHelpers.MakeButton(this, "Cancel", 620, 458, 100, () => onClose());
        }

        UIText AddText(string text, float x, float y, float scale)
        {
            var t = new UIText(text, scale);
            t.Left.Set(x, 0);
            t.Top.Set(y, 0);
            Append(t);
            return t;
        }

        UIInput MakeColorBox(float x)
        {
            var box = new UIInput("0", true, false, 3);
            box.Left.Set(x, 0);
            box.Top.Set(222, 0);
            box.Width.Set(60, 0);
            box.Height.Set(30, 0);
            Append(box);
            return box;
        }

        /// <summary>Opens the painter for an item type. Loads an existing sprite if it is small enough to edit.</summary>
        public void Open(string itemKind, string existingPath)
        {
            kind = string.Equals(itemKind, "Icon", StringComparison.OrdinalIgnoreCase) ? "Icon"
                : string.Equals(itemKind, "Material", StringComparison.OrdinalIgnoreCase) || ItemKinds.IsArmor(itemKind) || ItemKinds.IsAccessory(itemKind) ? "Material"
                : string.Equals(itemKind, "Projectile", StringComparison.OrdinalIgnoreCase) ? "Projectile" : "Sword";
            maxSide = kind == "Icon" ? 80 : MaxSide;

            if (kind == "Icon")
            {
                sizes = new[] { 40, 64, 80 };
                infoText.SetText("Mod icon: shown at 80x80 on the Workshop and mod list. Smaller drawings are enlarged to fit.");
            }
            else if (kind == "Projectile")
            {
                sizes = new[] { 16, 24, 32, 48 };
                infoText.SetText("Projectiles: 16-32 px is standard. Draw it pointing UP; the Angle setting turns it to face where it flies.");
            }
            else if (kind == "Material")
            {
                sizes = new[] { 16, 20, 24, 32 };
                infoText.SetText("Materials: 16-24 px is standard. Fill most of the frame; no scaling needed.");
            }
            else
            {
                sizes = new[] { 32, 40, 48, 64 };
                infoText.SetText("Swords: 32-48 px is standard (Iron Broadsword is about 40 px). Handle bottom-left, point top-right.");
            }

            bool loaded = false;
            if (!string.IsNullOrWhiteSpace(existingPath) && File.Exists(existingPath))
            {
                try
                {
                    using (var fs = File.OpenRead(existingPath))
                    {
                        Texture2D t = Texture2D.FromStream(Main.graphics.GraphicsDevice, fs);
                        if (ReadPixels(t, t.Bounds, out int w, out int h, out Color[] data))
                        {
                            canvas.Init(w, h, data);
                            loaded = true;
                        }
                        t.Dispose();
                    }
                }
                catch
                {
                    loaded = false;
                }
            }

            if (!loaded)
            {
                int start = kind == "Icon" ? 40 : kind == "Material" ? 20 : kind == "Projectile" ? 24 : 40;
                canvas.Init(start, start, null);
            }

            sizeIndex = canvas.W == canvas.H ? Array.IndexOf(sizes, canvas.W) : -1;
            UpdateSizeButton();
            SelectTool(PaintTool.Pencil);
            SetColor(canvas.Current);
            statusText.SetText(loaded ? "Loaded your existing sprite." : "Blank canvas at the standard size.");
        }

        // ---------- starting from an existing picture ----------

        /// <summary>
        /// Copies a texture's frame into painter pixels, shrinking it to fit MaxSide if needed (averaging, so detail
        /// blends rather than being dropped). Fully transparent borders are trimmed first.
        /// </summary>
        bool ReadPixels(Texture2D tex, Rectangle frame, out int w, out int h, out Color[] pixels)
        {
            w = h = 0;
            pixels = null;
            if (tex == null || frame.Width <= 0 || frame.Height <= 0) return false;

            var src = new Color[frame.Width * frame.Height];
            tex.GetData(0, frame, src, 0, src.Length);

            // Trim empty borders so the sprite fills the canvas.
            int minX = frame.Width, minY = frame.Height, maxX = -1, maxY = -1;
            for (int y = 0; y < frame.Height; y++)
                for (int x = 0; x < frame.Width; x++)
                    if (src[y * frame.Width + x].A > 0)
                    {
                        minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                    }
            if (maxX < 0) return false;   // nothing visible
            int sw = maxX - minX + 1, sh = maxY - minY + 1;

            float scale = Math.Min(1f, maxSide / (float)Math.Max(sw, sh));
            w = Math.Max(1, (int)Math.Round(sw * scale));
            h = Math.Max(1, (int)Math.Round(sh * scale));
            pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                int y0 = minY + (int)(y / scale), y1 = Math.Max(y0 + 1, minY + (int)((y + 1) / scale));
                for (int x = 0; x < w; x++)
                {
                    int x0 = minX + (int)(x / scale), x1 = Math.Max(x0 + 1, minX + (int)((x + 1) / scale));
                    float r = 0, g = 0, b = 0, a = 0;
                    int n = 0;
                    for (int yy = y0; yy < Math.Min(y1, minY + sh); yy++)
                        for (int xx = x0; xx < Math.Min(x1, minX + sw); xx++)
                        {
                            Color c = src[yy * frame.Width + xx];
                            r += c.R * c.A; g += c.G * c.A; b += c.B * c.A; a += c.A;
                            n++;
                        }
                    if (n == 0 || a <= 0f) continue;
                    float alpha = a / n;
                    // Pixel art reads best fully solid or fully clear.
                    if (alpha < 100f) continue;
                    pixels[y * w + x] = new Color((int)(r / a), (int)(g / a), (int)(b / a), 255);
                }
            }
            return true;
        }

        void LoadTexture(Texture2D tex, Rectangle frame, string what)
        {
            try
            {
                if (!ReadPixels(tex, frame, out int w, out int h, out Color[] data))
                {
                    statusText.SetText("That picture is empty.");
                    return;
                }
                canvas.LoadPixels(w, h, data);
                sizeIndex = canvas.W == canvas.H ? Array.IndexOf(sizes, canvas.W) : -1;
                UpdateSizeButton();
                bool shrunk = frame.Width > maxSide || frame.Height > maxSide;
                statusText.SetText($"Loaded {what} ({w}x{h}{(shrunk ? ", shrunk to fit" : "")}). Paint over it, then Save.");
            }
            catch (Exception e)
            {
                statusText.SetText("Couldn't read that picture: " + e.Message);
            }
        }

        void StartFromChosen()
        {
            (Texture2D Texture, Rectangle Frame) chosen = ChosenSprite != null ? ChosenSprite() : (null, Rectangle.Empty);
            if (chosen.Texture == null)
            {
                statusText.SetText("No sprite is chosen in the window behind this one.");
                return;
            }
            Rectangle frame = chosen.Frame.Width > 0 ? chosen.Frame : chosen.Texture.Bounds;
            LoadTexture(chosen.Texture, frame, "the chosen sprite");
        }

        void StartFromFile()
        {
            if (Main.dedServ) return;
            var dialog = new NativeFileDialog();
            var filters = new[] { new ExtensionFilter("Image Files", "png", "jpg", "jpeg") };
            string path = dialog.OpenFilePanel("Pick a picture to paint over", filters);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

            try
            {
                using (var fs = File.OpenRead(path))
                {
                    Texture2D t = Texture2D.FromStream(Main.graphics.GraphicsDevice, fs);
                    LoadTexture(t, t.Bounds, Path.GetFileName(path));
                    t.Dispose();
                }
            }
            catch (Exception e)
            {
                statusText.SetText("Couldn't open that file: " + e.Message);
            }
        }

        void CycleSize()
        {
            sizeIndex = (sizeIndex + 1) % sizes.Length;
            int n = sizes[sizeIndex];
            canvas.Resize(n, n);
            UpdateSizeButton();
        }

        void UpdateSizeButton() => UIHelpers.SetButtonText(sizeBtn, $"Size: {canvas.W}x{canvas.H}", 125);

        void SelectTool(PaintTool tool)
        {
            canvas.Tool = tool;
            for (int i = 0; i < toolButtons.Length; i++)
                toolButtons[i].BorderColor = i == (int)tool ? Color.Gold : Color.Black;
        }

        void SetColor(Color c)
        {
            canvas.Current = c;

            if (!rBox.Focused) rBox.Text = c.R.ToString();
            if (!gBox.Focused) gBox.Text = c.G.ToString();
            if (!bBox.Focused) bBox.Text = c.B.ToString();

            currentSwatch.BackgroundColor = c;
            foreach (UIPanel sw in swatches)
                sw.BorderColor = sw.BackgroundColor == c ? Color.Gold : Color.Black;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            // Typing in the RGB boxes changes the current colour live.
            if (rBox.Focused || gBox.Focused || bBox.Focused)
            {
                var c = new Color(ParseByte(rBox), ParseByte(gBox), ParseByte(bBox));
                if (c != canvas.Current)
                {
                    canvas.Current = c;
                    currentSwatch.BackgroundColor = c;
                    foreach (UIPanel sw in swatches)
                        sw.BorderColor = sw.BackgroundColor == c ? Color.Gold : Color.Black;
                }
            }
        }

        static int ParseByte(UIInput box) => int.TryParse(box.Text, out int v) ? Math.Clamp(v, 0, 255) : 0;

        void Save()
        {
            if (canvas.IsEmpty())
            {
                statusText.SetText("Draw something first.");
                return;
            }

            try
            {
                string folder = Path.Combine(ItemStore.Folder, "Sprites");
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, $"{(kind == "Icon" ? "icon" : "sprite")}_{DateTime.Now:yyyyMMdd_HHmmss}.png");

                using (var tex = new Texture2D(Main.graphics.GraphicsDevice, canvas.W, canvas.H))
                {
                    tex.SetData(canvas.Pixels);
                    using (var fs = File.Create(file))
                        tex.SaveAsPng(fs, canvas.W, canvas.H);
                }

                onSaved(file);
                onClose();
            }
            catch (Exception e)
            {
                statusText.SetText("Could not save: " + e.Message);
            }
        }
    }
}
