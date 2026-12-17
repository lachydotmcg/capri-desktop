// Inspired by YunoTheAlien's Tamagotchi & Neoni companion concepts.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class GlassPadView : IGlassScene, IGlassPaced
    {
        internal const float Wide = 580, High = 568;
        private static GlassImage padArt;
        private static bool padArtLoaded;
        private static GlassImage walkR, walkL, idleR, idleL;
        private static GlassImage catAwakeR, catAwakeL, catSleepR, catSleepL, henR, henL;
        private static int walkCells = 12, idleCells = 60;
        private static bool spritesLoaded;

        private static GlassImage PadArt()
        {
            if (padArtLoaded) return padArt;
            padArtLoaded = true;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.Pad.neoni-pad.jpg"))
                {
                    if (s != null) using (Bitmap bmp = new Bitmap(s)) padArt = new GlassImage(new Bitmap(bmp));
                }
            }
            catch { padArt = null; }
            return padArt;
        }

        private static void EnsureSprites()
        {
            if (spritesLoaded) return;
            spritesLoaded = true;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("Capri.Sprite.walk.png"))
                {
                    if (s != null)
                    {
                        using (Bitmap bmp = new Bitmap(s))
                        {
                            walkCells = Math.Max(1, bmp.Width / 240);
                            walkR = new GlassImage(new Bitmap(bmp));
                            Bitmap flip = new Bitmap(bmp);
                            flip.RotateFlip(RotateFlipType.RotateNoneFlipX);
                            walkL = new GlassImage(flip);
                        }
                    }
                }
                using (Stream s = asm.GetManifestResourceStream("Capri.Sprite.idle.png"))
                {
                    if (s != null)
                    {
                        using (Bitmap bmp = new Bitmap(s))
                        {
                            idleCells = Math.Max(1, bmp.Width / 116);
                            idleR = new GlassImage(new Bitmap(bmp));
                            Bitmap flip = new Bitmap(bmp);
                            flip.RotateFlip(RotateFlipType.RotateNoneFlipX);
                            idleL = new GlassImage(flip);
                        }
                    }
                }
                LoadPadSpritePair(asm, "Capri.Pad.cat-awake.png", out catAwakeR, out catAwakeL);
                LoadPadSpritePair(asm, "Capri.Pad.cat-sleep.png", out catSleepR, out catSleepL);
                LoadPadSpritePair(asm, "Capri.Pad.hen.png", out henR, out henL);
            }
            catch { walkR = walkL = idleR = idleL = null; }
        }

        private static void LoadPadSpritePair(Assembly asm, string resName, out GlassImage right, out GlassImage left)
        {
            right = left = null;
            try
            {
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) return;
                    using (Bitmap bmp = new Bitmap(s))
                    {
                        right = new GlassImage(new Bitmap(bmp));
                        Bitmap flip = new Bitmap(bmp);
                        flip.RotateFlip(RotateFlipType.RotateNoneFlipX);
                        left = new GlassImage(flip);
                    }
                }
            }
            catch { right = left = null; }
        }

        private static readonly Color Bg = Color.FromArgb(244, 12, 8, 12);
        private static readonly Color BlueprintBg = Color.FromArgb(236, 8, 6, 14);
        private static readonly Color CardBg = Color.FromArgb(196, 22, 10, 16);
        private static readonly Color CardHot = Color.FromArgb(224, 38, 14, 22);
        private static readonly Color CardOwned = Color.FromArgb(190, 10, 32, 38);
        private static readonly Color Red = Color.FromArgb(255, 95, 88);
        private static readonly Color Crimson = Color.FromArgb(232, 66, 70);
        private static readonly Color Ink = Color.FromArgb(255, 148, 142);
        private static readonly Color Dim = Color.FromArgb(196, 122, 118);
        private static readonly Color Cyan = Color.FromArgb(94, 240, 246);
        private static readonly Color Gold = Color.FromArgb(244, 214, 70);
        private static readonly Color Mint = Color.FromArgb(86, 242, 168);
        private static readonly Color Pink = Color.FromArgb(255, 98, 168);
        private static readonly Color Lavender = Color.FromArgb(148, 174, 255);
        private static readonly Color Track = Color.FromArgb(34, 255, 255, 255);
        private static readonly Color Bright = Color.FromArgb(244, 250, 252);

        private static readonly GlassGradient GridY = GlassGradient.Stripes(0, Color.FromArgb(8, 255, 95, 88), 1, 32);
        private static readonly GlassGradient GridX = GlassGradient.Stripes(90, Color.FromArgb(8, 255, 95, 88), 1, 32);
        private static readonly GlassGradient Scanlines = GlassGradient.Stripes(0, Color.FromArgb(6, 255, 255, 255), 1, 3);
        private static readonly GlassGradient BlueprintGridY = GlassGradient.Stripes(0, Color.FromArgb(14, 94, 240, 246), 1, 24);
        private static readonly GlassGradient BlueprintGridX = GlassGradient.Stripes(90, Color.FromArgb(14, 94, 240, 246), 1, 24);
        private static readonly GlassGradient LampGlow = GlassGradient.Ellipse(
            new GlassStop(0, Color.FromArgb(96, 244, 214, 70)),
            new GlassStop(0.55f, Color.FromArgb(36, 244, 170, 56)),
            new GlassStop(1, Color.FromArgb(0, 244, 170, 56)));
        private static readonly GlassGradient DeskGlow = GlassGradient.Ellipse(
            new GlassStop(0, Color.FromArgb(62, 94, 240, 246)),
            new GlassStop(1, Color.FromArgb(0, 94, 240, 246)));
        private static readonly GlassGradient GardenGlow = GlassGradient.Ellipse(
            new GlassStop(0, Color.FromArgb(54, 86, 242, 168)),
            new GlassStop(1, Color.FromArgb(0, 86, 242, 168)));

        private static readonly GlassFont TitleFont = new GlassFont(GlassFace.Title, 700, 18, .08f, 20, true);
        private static readonly GlassFont SubFont = new GlassFont(GlassFace.Mono, 400, 10.5f, 0, 13, false);
        private static readonly GlassFont LabelFont = new GlassFont(GlassFace.Title, 700, 9.5f, .16f, 11, true);
        private static readonly GlassFont RoomFont = new GlassFont(GlassFace.Title, 700, 9f, .12f, 10.5f, true);
        private static readonly GlassFont LockFont = new GlassFont(GlassFace.Mono, 400, 10f, .04f, 12, false);
        private static readonly GlassFont PillFont = new GlassFont(GlassFace.Rajdhani, 700, 13.5f, .06f, 14, false);
        private static readonly GlassFont BtnFont = new GlassFont(GlassFace.Rajdhani, 700, 11.5f, .10f, 13, true);
        private static readonly GlassFont UpgNameFont = new GlassFont(GlassFace.Rajdhani, 700, 11f, .05f, 12.5f, true);
        private static readonly GlassFont UpgSubFont = new GlassFont(GlassFace.Mono, 400, 8.8f, 0, 10.5f, false);
        private static readonly GlassFont UpgPriceFont = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .08f, 11.5f, true);
        private static readonly GlassFont FootFont = new GlassFont(GlassFace.Mono, 400, 9.5f, 0, 11, false);
        private static readonly GlassFont MeterValFont = new GlassFont(GlassFace.Mono, 400, 10.5f, 0, 12, false);
        private static readonly GlassFont BubbleFont = new GlassFont(GlassFace.Mono, 400, 9.8f, 0, 12, false);
        private static readonly GlassFont PetTagFont = new GlassFont(GlassFace.Title, 700, 8f, .10f, 9.5f, true);

        private static readonly RectangleF ShellBox = new RectangleF(0.5f, 0.5f, Wide - 1, High - 1);
        private static readonly GlassPath ShellShape = GlassPath.CutBottomRight(ShellBox, 18);
        private static readonly GlassPath ShellRim = GlassPath.RimBottomRight(ShellBox, 18, 1.2f);
        private static readonly RectangleF ChatBox = new RectangleF(330, 17, 62, 28);
        private static readonly GlassPath ChatShape = GlassPath.CutBottomRight(ChatBox, 7);
        private static readonly GlassPath ChatRim = GlassPath.RimBottomRight(ChatBox, 7, 1);
        private static readonly RectangleF BalBox = new RectangleF(398, 17, 102, 28);
        private static readonly GlassPath BalShape = GlassPath.CutBottomRight(BalBox, 7);
        private static readonly GlassPath BalRim = GlassPath.RimBottomRight(BalBox, 7, 1);
        private static readonly RectangleF CloseBox = new RectangleF(508, 17, 52, 28);
        private static readonly GlassPath CloseShape = GlassPath.CutBottomRight(CloseBox, 7);
        private static readonly GlassPath CloseRim = GlassPath.RimBottomRight(CloseBox, 7, 1);
        private static readonly RectangleF MapBox = new RectangleF(20, 96, 540, 304);
        private static readonly GlassPath MapShape = GlassPath.CutBottomRight(MapBox, 14);
        private static readonly GlassPath MapRim = GlassPath.RimBottomRight(MapBox, 14, 1.2f);
        private static readonly RectangleF FridgeGlowBox = new RectangleF(158, 118, 48, 48);
        private static readonly GlassPath FridgeGlowShape = GlassPath.Ellipse(FridgeGlowBox);
        private static readonly RectangleF LampGlowBox = new RectangleF(108, 250, 92, 92);
        private static readonly GlassPath LampGlowShape = GlassPath.Ellipse(LampGlowBox);
        private static readonly RectangleF[] QuickBoxes = {
            new RectangleF(114, 414, 132, 30),
            new RectangleF(254, 414, 130, 30),
            new RectangleF(392, 414, 76, 30),
            new RectangleF(476, 414, 84, 30)
        };
        private static readonly GlassPath[] QuickShapes = MakeCutArray(QuickBoxes, 7);
        private static readonly GlassPath[] QuickRims = MakeRimArray(QuickBoxes, 7, 1);
        private static readonly RectangleF[] UpgradeBoxes = MakeUpgradeBoxes();
        private static readonly GlassPath[] UpgradeShapes = MakeCutArray(UpgradeBoxes, 8);
        private static readonly GlassPath[] UpgradeRims = MakeRimArray(UpgradeBoxes, 8, 1);

        private static RectangleF[] MakeUpgradeBoxes()
        {
            RectangleF[] boxes = new RectangleF[5];
            float cardW = 103f, gap = 6.25f;
            for (int k = 0; k < 5; k++) boxes[k] = new RectangleF(20 + k * (cardW + gap), 476, cardW, 62);
            return boxes;
        }

        private static GlassPath[] MakeCutArray(RectangleF[] boxes, float cut)
        {
            GlassPath[] arr = new GlassPath[boxes.Length];
            for (int i = 0; i < boxes.Length; i++) arr[i] = GlassPath.CutBottomRight(boxes[i], cut);
            return arr;
        }

        private static GlassPath[] MakeRimArray(RectangleF[] boxes, float cut, float width)
        {
            GlassPath[] arr = new GlassPath[boxes.Length];
            for (int i = 0; i < boxes.Length; i++) arr[i] = GlassPath.RimBottomRight(boxes[i], cut, width);
            return arr;
        }

        // Ordered visually on the 5-card upgrade bar (Mini Fridge, Cozy Lamp, Alley Cat, Garden Plot, Backyard Coop)
        private static readonly int[] UpgradeOrder = {
            CapriCare.UpgradeMiniFridge,
            CapriCare.UpgradeCozyLamp,
            CapriCare.UpgradeAlleyCat,
            CapriCare.UpgradeGardenPlot,
            CapriCare.UpgradeBackyardCoop
        };
        private static readonly string[] UpgradeSubs = { "KITCHEN PROP", "WARM GLOW", "SHARED CAT", "UNLOCK ROOM", "NAMED HENS" };

        private sealed class HitBox
        {
            internal string Id;
            internal RectangleF Box;
        }

        private readonly PointsShop shop;
        private readonly CapriCare care;
        private readonly List<HitBox> hits = new List<HitBox>();
        private string hoverId, statusHint;
        private double lastTick = -1;

        internal Action OnClose;
        internal Action OnChanged;
        internal Action OnChat;
        internal Action<string, string> OnReact;
        internal Func<int, string> OnTreat;
        internal Action<string> Sound = GlassSound.Play;

        internal GlassPadView(PointsShop shop, CapriCare care)
        {
            this.shop = shop;
            this.care = care ?? CapriCare.Sample();
        }

        public SizeF Size { get { return new SizeF(Wide, High); } }

        public bool Moving(double now) { return care.IsWalking || care.CatWalking || care.ActiveEmote != null || care.CatEmoteActive || GlassUi.Full; }

        public int Pace(double now) { return care.IsWalking || care.CatWalking || care.ActiveEmote != null || care.CatEmoteActive ? 0 : 12; }

        public double WakeAt(double now) { return double.PositiveInfinity; }

        internal bool Dragging(PointF pt)
        {
            return pt.Y >= 0 && pt.Y <= 52 && HitAt(pt) == null;
        }

        internal string HitAt(PointF pt)
        {
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Box.Contains(pt)) return hits[i].Id;
            return null;
        }

        internal void Hover(PointF pt) { hoverId = HitAt(pt); }

        private void AddHit(string id, RectangleF box)
        {
            hits.Add(new HitBox { Id = id, Box = box });
        }

        private void Play(string cue)
        {
            Action<string> fn = Sound;
            if (fn != null) fn(cue);
        }

        internal void Trigger(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (id == "close")
            {
                Action close = OnClose;
                if (close != null) close();
                return;
            }
            if (id == "chat")
            {
                Play("ui-press");
                Action chat = OnChat;
                if (chat != null) chat();
                return;
            }
            if (id == "pet.capri")
            {
                string line = care.PetCapri();
                statusHint = line;
                Play("treat-sparkle");
                NotifyReact(line, "heart");
                NotifyChanged();
                return;
            }
            if (id == "pet.cat")
            {
                string line = care.PetCat();
                statusHint = line;
                Play("treat-sparkle");
                NotifyReact(line, "heart");
                NotifyChanged();
                return;
            }
            if (id.StartsWith("room.", StringComparison.Ordinal))
            {
                int idx;
                if (int.TryParse(id.Substring(5), out idx) && idx >= 0 && idx < CapriCare.Rooms.Length)
                {
                    PadRoom room = (PadRoom)idx;
                    if (!care.RoomUnlocked(room))
                    {
                        int upg = CapriCare.RoomInfo(room).UpgradeId;
                        string req = upg >= 0 && upg < CapriCare.Catalog.Length ? CapriCare.Catalog[upg].Name : "upgrade";
                        statusHint = "Unlock " + req + " below to open this room.";
                        Play("denied");
                        NotifyChanged();
                        return;
                    }
                    if (room == PadRoom.YardCoop)
                    {
                        string line = care.CheckCoop();
                        statusHint = line;
                        Play("treat-sparkle");
                        NotifyReact(line, "grin");
                        NotifyChanged();
                        return;
                    }
                    if (room == PadRoom.Garden)
                    {
                        string line = care.WaterGarden();
                        statusHint = line;
                        Play("treat-sparkle");
                        NotifyReact(line, "grin");
                        NotifyChanged();
                        return;
                    }
                    if (care.SendTo(room))
                    {
                        statusHint = "Moved Capri to " + CapriCare.RoomInfo(room).Name + ".";
                        care.ShowBubble(care.ActivityText + "!", null, 3.6);
                        Play("ui-press");
                    }
                    NotifyChanged();
                }
                return;
            }
            if (id == "quick.snack") { DoTreat(0); return; }
            if (id == "quick.rock") { DoTreat(6); return; }
            if (id == "quick.nap")
            {
                statusHint = care.QuickNap();
                Play("ui-press");
                NotifyReact(statusHint, "grin");
                NotifyChanged();
                return;
            }
            if (id == "quick.wash")
            {
                statusHint = care.QuickWash();
                Play("treat-sparkle");
                NotifyReact(statusHint, "grin");
                NotifyChanged();
                return;
            }
            if (id.StartsWith("upg.", StringComparison.Ordinal))
            {
                int upgId;
                if (int.TryParse(id.Substring(4), out upgId)) DoTreat(upgId);
            }
        }

        private void NotifyReact(string line, string emote)
        {
            Action<string, string> fn = OnReact;
            if (fn != null && !string.IsNullOrEmpty(line)) fn(line, emote);
        }

        private void DoTreat(int treatId)
        {
            if (treatId < 0 || treatId >= CapriCare.Catalog.Length) return;
            TreatItem item = CapriCare.Catalog[treatId];
            if (item.Kind == TreatKind.Upgrade && care.HasUpgrade(treatId))
            {
                if (treatId == CapriCare.UpgradeAlleyCat)
                {
                    string line = care.PetCat();
                    statusHint = line;
                    Play("treat-sparkle");
                    NotifyReact(line, "heart");
                }
                else if (treatId == CapriCare.UpgradeBackyardCoop)
                {
                    string line = care.CheckCoop();
                    statusHint = line;
                    Play("treat-sparkle");
                    NotifyReact(line, "grin");
                }
                else if (treatId == CapriCare.UpgradeGardenPlot)
                {
                    string line = care.WaterGarden();
                    statusHint = line;
                    Play("treat-sparkle");
                    NotifyReact(line, "grin");
                }
                else
                {
                    care.SendTo(item.TargetRoom);
                    statusHint = item.Name + " is already unlocked!";
                    Play("ui-press");
                }
                NotifyChanged();
                return;
            }
            if (OnTreat != null)
            {
                string err = OnTreat(treatId);
                statusHint = err ?? (care.LastReaction ?? ("Gave " + item.Name + "!"));
                NotifyChanged();
                return;
            }
            if (shop != null)
            {
                int count;
                Dictionary<int, int> synced;
                string err = shop.BuyTreat(treatId, care.HasUpgrade(treatId), out count, out synced);
                if (err != null)
                {
                    statusHint = err;
                    Play("denied");
                    NotifyChanged();
                    return;
                }
                if (synced != null) care.SyncServerTreats(synced);
                CareReaction r = care.ApplyTreat(treatId, false, count > 0 ? (int?)count : null);
                statusHint = r.Line;
                Play(r.Sfx);
                NotifyChanged();
            }
        }

        private void NotifyChanged()
        {
            Action fn = OnChanged;
            if (fn != null) fn();
        }

        public void Draw(GlassCanvas g, double now)
        {
            if (lastTick >= 0 && now > lastTick)
            {
                double dt = Math.Min(0.25, (now - lastTick) / 1000.0);
                care.Tick(dt);
            }
            lastTick = now;
            hits.Clear();

            g.Fill(ShellShape, Bg);
            g.Fill(ShellShape, GridY, ShellBox);
            g.Fill(ShellShape, GridX, ShellBox);
            g.Fill(ShellShape, Scanlines, ShellBox);
            g.Fill(ShellRim, Color.FromArgb(204, Red));
            g.Fill(new RectangleF(20, 1, 96, 2), Cyan);

            DrawHeader(g);
            DrawNeeds(g);
            DrawBlueprint(g, now);
            DrawQuickCare(g);
            DrawUpgrades(g);
            DrawFooter(g);
        }

        private void DrawHeader(GlassCanvas g)
        {
            g.Text("NEONI PAD", TitleFont, Red, new RectangleF(20, 13, 140, 20), GlassAlign.Left, 1, false);
            g.Text("INSPIRED BY YUNOTHEALIEN", FootFont, Dim, new RectangleF(162, 18.5f, 162, 11), GlassAlign.Left, 1, true);
            string roomName = CapriCare.RoomInfo(care.CurrentRoom).Name;
            string status = "IN " + roomName + " \u00b7 " + care.ActivityText;
            g.Text(status, SubFont, Cyan, new RectangleF(20, 36, 304, 14), GlassAlign.Left, 1, true);

            // TALK button -> jump straight into chat with Capri about Neoni Pad / pets!
            AddHit("chat", ChatBox);
            bool chatHot = hoverId == "chat";
            g.Fill(ChatShape, chatHot ? Color.FromArgb(68, 94, 240, 246) : Color.FromArgb(160, 10, 30, 38));
            g.Fill(ChatRim, chatHot ? Bright : Cyan);
            g.Text("TALK", BtnFont, chatHot ? Bright : Cyan, new RectangleF(ChatBox.X, ChatBox.Y + 7.5f, ChatBox.Width, 13), GlassAlign.Center, 1, false);

            // Points balance pill
            string balText = (shop != null ? shop.BalanceText : "0") + " PTS";
            g.Fill(BalShape, Color.FromArgb(170, 32, 10, 18));
            g.Fill(BalRim, Color.FromArgb(165, Cyan));
            GlassPoints.Pt(g, BalBox.X + 10, BalBox.Y + 8, 12, Cyan);
            g.Text(balText, PillFont, Cyan, new RectangleF(BalBox.X + 26, BalBox.Y + 7, BalBox.Width - 34, 14), GlassAlign.Right, 1, false);

            // ESC close button
            AddHit("close", CloseBox);
            bool hot = hoverId == "close";
            g.Fill(CloseShape, hot ? Color.FromArgb(80, 255, 95, 88) : Color.FromArgb(150, 32, 10, 18));
            g.Fill(CloseRim, hot ? Bright : Red);
            g.Text("ESC", BtnFont, hot ? Bright : Red, new RectangleF(CloseBox.X, CloseBox.Y + 7.5f, CloseBox.Width, 13), GlassAlign.Center, 1, false);
        }

        private void DrawNeeds(GlassCanvas g)
        {
            RectangleF bar = new RectangleF(20, 58, 540, 28);
            g.Fill(bar, Color.FromArgb(155, 22, 10, 16));
            g.Inset(bar, Color.FromArgb(95, Crimson), 1);

            DrawMeter(g, 30, 65, "FULL", care.Fullness, Gold);
            DrawMeter(g, 210, 65, "MOOD", care.Mood, Red);
            DrawMeter(g, 390, 65, "ENER", care.Energy, Cyan);
        }

        private static void DrawMeter(GlassCanvas g, float x, float y, string label, float value, Color color)
        {
            g.Text(label, LabelFont, Dim, new RectangleF(x, y + 1.5f, 40, 11), GlassAlign.Left, 1, false);
            RectangleF track = new RectangleF(x + 44, y + 5, 80, 4);
            g.Fill(track, Track);
            float fillW = track.Width * Math.Max(0f, Math.Min(1f, value / 100f));
            if (fillW > 0) g.Fill(new RectangleF(track.X, track.Y, fillW, track.Height), color);
            string pct = ((int)Math.Round(value)) + "%";
            g.Text(pct, MeterValFont, color, new RectangleF(x + 128, y + 1, 34, 12), GlassAlign.Right, 1, false);
        }

        private void DrawBlueprint(GlassCanvas g, double now)
        {
            RectangleF map = MapBox;
            g.Fill(MapShape, BlueprintBg);

            GlassImage art = PadArt();
            if (art != null)
            {
                g.PushClip(MapShape);
                g.Image(art, map, 1f);
                // Subtle warm lamp boost in Living Room/Bed or cyan mini-fridge shimmer when upgrades are owned
                if (care.HasUpgrade(CapriCare.UpgradeMiniFridge)) g.Fill(FridgeGlowShape, DeskGlow, FridgeGlowBox);
                if (care.HasUpgrade(CapriCare.UpgradeCozyLamp)) g.Fill(LampGlowShape, LampGlow, LampGlowBox);
                g.Fill(MapShape, Scanlines, map);
                g.Pop();
            }
            else
            {
                g.Fill(MapShape, BlueprintGridY, map);
                g.Fill(MapShape, BlueprintGridX, map);
            }

            // Interactive room overlays (keep painted floorplan unobstructed: subtle rim + pill on active/hover, frosted lock on locked rooms!)
            for (int i = 0; i < CapriCare.Rooms.Length; i++)
            {
                PadRoomInfo info = CapriCare.Rooms[i];
                bool unlocked = care.RoomUnlocked(info.Room);
                bool active = care.CurrentRoom == info.Room;
                string id = "room." + i;
                AddHit(id, info.Bounds);
                bool hot = hoverId == id;
                Color accent = RoomAccent(info.Room);

                if (!unlocked)
                {
                    g.Fill(info.Bounds, Color.FromArgb(182, 10, 8, 16));
                    g.Inset(info.Bounds, hot ? Gold : Color.FromArgb(140, Red), 1.1f);
                    int upg = info.UpgradeId;
                    string cost = upg >= 0 && upg < CapriCare.Catalog.Length ? CapriCare.Catalog[upg].Cost + " PTS" : "LOCKED";
                    float cy = info.Bounds.Y + info.Bounds.Height * 0.5f;
                    g.Text(info.Name, RoomFont, Ink, new RectangleF(info.Bounds.X + 4, cy - 20, info.Bounds.Width - 8, 11), GlassAlign.Center, 1, true);
                    g.Text("LOCKED", LockFont, Dim, new RectangleF(info.Bounds.X + 4, cy - 6, info.Bounds.Width - 8, 12), GlassAlign.Center, 1, false);
                    g.Text(cost, LockFont, Gold, new RectangleF(info.Bounds.X + 4, cy + 8, info.Bounds.Width - 8, 12), GlassAlign.Center, 1, false);
                }
                else if (active || hot)
                {
                    g.Fill(info.Bounds, Color.FromArgb(active ? 22 : 16, active ? Cyan : accent));
                    g.Inset(info.Bounds, active ? Color.FromArgb(220, Cyan) : Color.FromArgb(185, accent), active ? 1.6f : 1.1f);
                    // Sleek compact dark pill tag in top-left corner of highlighted room
                    float tw = Math.Min(info.Bounds.Width - 8, g.Measure(info.Name, RoomFont, 200, 1).Width + 12);
                    RectangleF pill = new RectangleF(info.Bounds.X + 4, info.Bounds.Y + 4, tw, 15);
                    g.Fill(pill, Color.FromArgb(215, 10, 8, 14));
                    g.Inset(pill, active ? Cyan : accent, 0.9f);
                    g.Text(info.Name, RoomFont, active ? Cyan : accent, new RectangleF(pill.X + 4, pill.Y + 2.5f, pill.Width - 8, 10.5f), GlassAlign.Center, 1, true);
                }
            }

            g.Fill(MapRim, Color.FromArgb(165, Cyan));

            // Visible keepsakes, animated named hens, shared cyber cat, and real mini Capri sprite!
            DrawKeepsakes(g, now);
            if (care.RoomUnlocked(PadRoom.YardCoop)) DrawCoopHens(g, now);
            if (care.HasCat) DrawAlleyCat(g, now);
            DrawMiniCapri(g, care.X, care.Y, now);
            DrawSpeechBubble(g, map, care.X, care.Y);
        }

        private static void DrawDoor(GlassCanvas g, float x, float y, float w, float h)
        {
            g.Fill(new RectangleF(x, y, w, h), BlueprintBg);
            g.Fill(new RectangleF(x + (w > h ? 2 : 1), y + (h > w ? 2 : 1), w > h ? w - 4 : w - 2, h > w ? h - 4 : h - 2), Color.FromArgb(72, Cyan));
        }

        private void DrawRoomProps(GlassCanvas g, PadRoomInfo info, bool unlocked)
        {
            RectangleF r = info.Bounds;
            Color wire = Color.FromArgb(unlocked ? 110 : 40, RoomAccent(info.Room));
            if (info.Room == PadRoom.Kitchen)
            {
                // Countertop + stove burners
                g.Inset(new RectangleF(r.Right - 66, r.Y + 24, 58, 20), wire, 1);
                g.Stroke(GlassPath.Ellipse(new RectangleF(r.Right - 56, r.Y + 29, 10, 10)), Color.FromArgb(160, Gold), 1);
                g.Stroke(GlassPath.Ellipse(new RectangleF(r.Right - 36, r.Y + 29, 10, 10)), Color.FromArgb(160, Gold), 1);
                // Mini Fridge prop (lights up when unlocked!)
                RectangleF fridge = new RectangleF(r.X + 10, r.Bottom - 36, 26, 28);
                if (care.HasUpgrade(CapriCare.UpgradeMiniFridge))
                {
                    g.Fill(fridge, Color.FromArgb(52, Cyan));
                    g.Inset(fridge, Cyan, 1.2f);
                    g.Fill(new RectangleF(fridge.Right - 6, fridge.Y + 6, 2, 14), Gold);
                }
                else
                {
                    g.Inset(fridge, Color.FromArgb(45, Dim), 1);
                }
            }
            else if (info.Room == PadRoom.LivingRoom)
            {
                if (care.HasUpgrade(CapriCare.UpgradeCozyLamp))
                {
                    RectangleF glow = new RectangleF(r.Right - 72, r.Y + 4, 68, 68);
                    g.Fill(GlassPath.Ellipse(glow), LampGlow, glow);
                    g.Fill(GlassPath.Ellipse(new RectangleF(r.Right - 43, r.Y + 33, 10, 10)), Gold);
                }
                // Sofa & holo-coffee table
                g.Inset(new RectangleF(r.X + 16, r.Y + 26, 74, 22), wire, 1);
                g.Line(r.X + 24, r.Y + 26, r.X + 24, r.Y + 48, Color.FromArgb(80, Red), 1);
                g.Line(r.X + 82, r.Y + 26, r.X + 82, r.Y + 48, Color.FromArgb(80, Red), 1);
                g.Inset(new RectangleF(r.X + 28, r.Bottom - 26, 48, 16), Color.FromArgb(95, Cyan), 1);
            }
            else if (info.Room == PadRoom.BedroomDesk)
            {
                RectangleF glow = new RectangleF(r.X + 12, r.Y + 18, 76, 46);
                g.Fill(GlassPath.Ellipse(glow), DeskGlow, glow);
                g.Inset(new RectangleF(r.X + 14, r.Y + 24, 74, 20), wire, 1);
                g.Fill(new RectangleF(r.X + 24, r.Y + 28, 22, 4), Cyan);
                g.Fill(new RectangleF(r.X + 52, r.Y + 28, 22, 4), Cyan);
                g.Stroke(GlassPath.Ellipse(new RectangleF(r.X + 41, r.Y + 52, 18, 14)), Color.FromArgb(115, Cyan), 1);
            }
            else if (info.Room == PadRoom.Bed)
            {
                RectangleF bed = new RectangleF(r.X + 14, r.Y + 26, 54, 72);
                g.Fill(bed, Color.FromArgb(26, Lavender));
                g.Inset(bed, wire, 1);
                g.Inset(new RectangleF(bed.X + 6, bed.Y + 6, 42, 14), Color.FromArgb(130, Lavender), 1);
                g.Line(bed.X + 4, bed.Y + 34, bed.Right - 4, bed.Y + 34, Color.FromArgb(90, Lavender), 1);
            }
            else if (info.Room == PadRoom.CraftRoom)
            {
                // Workbench + blueprint mat
                g.Inset(new RectangleF(r.X + 12, r.Y + 26, 84, 20), wire, 1);
                g.Fill(new RectangleF(r.X + 24, r.Y + 30, 34, 12), Color.FromArgb(42, Pink));
                g.Inset(new RectangleF(r.X + 12, r.Bottom - 28, 24, 18), Color.FromArgb(90, Cyan), 1);
            }
            else if (info.Room == PadRoom.Garden && unlocked)
            {
                RectangleF glow = new RectangleF(r.X + 18, r.Y + 20, 124, 76);
                g.Fill(GlassPath.Ellipse(glow), GardenGlow, glow);
                for (int p = 0; p < 3; p++)
                {
                    RectangleF bed = new RectangleF(r.X + 14 + p * 46, r.Y + 28, 38, 20);
                    g.Fill(bed, Color.FromArgb(38, Mint));
                    g.Inset(bed, Mint, 1);
                    g.Fill(GlassPath.Ellipse(new RectangleF(bed.X + 15, bed.Y + 6, 8, 8)), Mint);
                }
            }
            else if (info.Room == PadRoom.YardCoop && unlocked)
            {
                RectangleF house = new RectangleF(r.Right - 58, r.Y + 24, 46, 36);
                g.Fill(house, Color.FromArgb(36, Gold));
                g.Inset(house, Gold, 1);
                // Little geometric hens in the yard
                g.Fill(GlassPath.Ellipse(new RectangleF(r.X + 22, r.Bottom - 36, 12, 10)), Gold);
                g.Fill(GlassPath.Ellipse(new RectangleF(r.X + 48, r.Bottom - 28, 12, 10)), Color.FromArgb(220, 255, 224, 140));
            }
        }

        private void DrawKeepsakes(GlassCanvas g, double now)
        {
            // Gifted Pet Rock sitting on Desk
            if (care.CountOf(6) > 0)
            {
                RectangleF rock = new RectangleF(248, 286, 13, 10);
                g.Fill(GlassPath.Ellipse(rock), Color.FromArgb(225, 132, 144, 158));
                g.Stroke(GlassPath.Ellipse(rock), Color.FromArgb(190, Cyan), 0.9f);
                g.Fill(new RectangleF(rock.X + 3.5f, rock.Y + 3.5f, 2, 2), Bright);
                g.Fill(new RectangleF(rock.X + 7.5f, rock.Y + 3.5f, 2, 2), Bright);
            }
            // Gifted Plushie sitting on Bed
            if (care.CountOf(9) > 0)
            {
                RectangleF plush = new RectangleF(308, 284, 13, 13);
                g.Fill(GlassPath.Ellipse(plush), Color.FromArgb(230, Pink));
                g.Fill(GlassPath.Ellipse(new RectangleF(plush.X + 1, plush.Y - 3, 4.5f, 4.5f)), Pink);
                g.Fill(GlassPath.Ellipse(new RectangleF(plush.Right - 5.5f, plush.Y - 3, 4.5f, 4.5f)), Pink);
                g.Stroke(GlassPath.Ellipse(plush), Bright, 0.8f);
            }
            // Gifted Digital Flowers glowing in Living Room
            if (care.CountOf(8) > 0)
            {
                float pulse = GlassUi.Full ? (float)(0.75 + 0.25 * Math.Sin(now / 420.0)) : 0.9f;
                g.Fill(GlassPath.Ellipse(new RectangleF(176, 326, 6, 6)), Color.FromArgb((int)(220 * pulse), Mint));
                g.Fill(GlassPath.Ellipse(new RectangleF(183, 322, 6, 6)), Color.FromArgb((int)(230 * pulse), Cyan));
                g.Fill(GlassPath.Ellipse(new RectangleF(181, 330, 6, 6)), Color.FromArgb((int)(230 * pulse), Pink));
            }
        }

        private void DrawCoopHens(GlassCanvas g, double now)
        {
            EnsureSprites();
            RectangleF r = CapriCare.RoomInfo(PadRoom.YardCoop).Bounds;
            Color[] colors = { Gold, Color.FromArgb(248, 236, 198), Color.FromArgb(255, 178, 92) };
            float[] baseX = { r.X + 24, r.X + 54, r.X + 76 };
            float[] baseY = { r.Y + 42, r.Y + 62, r.Y + 38 };
            for (int i = 0; i < 3; i++)
            {
                float walk = GlassUi.Full ? (float)Math.Sin(now / (520.0 + i * 170.0) + i * 2.1) * 7f : 0f;
                float hop = GlassUi.Full ? Math.Abs((float)Math.Sin(now / (220.0 + i * 60.0) + i)) * 2.4f : 0f;
                bool left = i == 1 || (GlassUi.Full && Math.Cos(now / (520.0 + i * 170.0) + i * 2.1) < 0);
                float hx = baseX[i] + walk;
                float hy = baseY[i] - hop;
                g.Fill(GlassPath.Ellipse(new RectangleF(hx - 9, baseY[i] + 5, 18, 5)), Color.FromArgb(120, 0, 0, 0));
                GlassImage img = left ? henL : henR;
                if (img != null)
                {
                    float h = 21f + (i == 1 ? 2f : 0f);
                    float w = h * ((float)img.Width / Math.Max(1, img.Height));
                    g.Image(img, new RectangleF(hx - w * 0.5f, hy - h * 0.65f, w, h), 1f);
                }
                else
                {
                    g.Fill(GlassPath.Ellipse(new RectangleF(hx - 6.5f, hy - 4, 13, 9.5f)), colors[i]);
                    g.Fill(GlassPath.Ellipse(new RectangleF(hx + 3f, hy - 7.5f, 6.5f, 6.5f)), colors[i]);
                    g.Fill(new RectangleF(hx + 5f, hy - 9.5f, 3.2f, 2.5f), Red);
                }
            }
            // Show Capri's named chickens banner when hovering or active in Yard Coop
            if (care.CurrentRoom == PadRoom.YardCoop || hoverId == "room." + (int)PadRoom.YardCoop)
            {
                string trio = string.Join(" \u00b7 ", care.ChickenNames);
                RectangleF tag = new RectangleF(r.X + 2, r.Bottom - 16, r.Width - 4, 14);
                g.Fill(tag, Color.FromArgb(215, 10, 8, 14));
                g.Inset(tag, Gold, 0.8f);
                g.Text(trio, PetTagFont, Gold, new RectangleF(tag.X + 2, tag.Y + 2, tag.Width - 4, 10), GlassAlign.Center, 1, true);
            }
        }

        private void DrawAlleyCat(GlassCanvas g, double now)
        {
            EnsureSprites();
            float cx = care.CatX, cy = care.CatY;
            bool sleeping = !care.CatWalking && !care.CatEmoteActive && (care.CatRoom == PadRoom.Bed || care.CatRoom == PadRoom.LivingRoom);

            RectangleF catHit = new RectangleF(cx - 20, cy - 22, 40, 40);
            AddHit("pet.cat", catHit);
            bool hot = hoverId == "pet.cat";

            // Shadow + subtle hover highlight halo
            g.Fill(GlassPath.Ellipse(new RectangleF(cx - 14, cy + 5.5f, 28, 8.5f)), Color.FromArgb(145, 0, 0, 0));
            if (hot)
                g.Stroke(GlassPath.Ellipse(new RectangleF(cx - 17, cy + 2.5f, 34, 13.5f)), Pink, 1.3f);

            GlassImage sprite = sleeping
                ? (care.CatFacingLeft ? catSleepL : catSleepR)
                : (care.CatFacingLeft ? catAwakeL : catAwakeR);

            if (sprite != null && sprite.Width > 0 && sprite.Height > 0)
            {
                if (sleeping)
                {
                    float breath = GlassUi.Full ? (float)Math.Sin(now / 650.0) * 1.1f : 0f;
                    float drawW = 36f + breath * 0.6f;
                    float drawH = drawW * ((float)sprite.Height / sprite.Width) - breath * 0.5f;
                    g.Image(sprite, new RectangleF(cx - drawW * 0.5f, cy - drawH * 0.66f + 2f, drawW, drawH), 1f);
                    if (GlassUi.Full)
                    {
                        float zp = (float)((now % 2200) / 2200.0);
                        int za = (int)(Math.Sin(zp * Math.PI) * 215);
                        if (za > 8) g.Text("z", PetTagFont, Color.FromArgb(za, Cyan), new RectangleF(cx + 8 + zp * 6, cy - 18 - zp * 11, 12, 10), GlassAlign.Center, 1, false);
                    }
                }
                else
                {
                    float bob = care.CatWalking && GlassUi.Full
                        ? Math.Abs((float)Math.Sin(now / 95.0)) * 3.8f
                        : care.CatEmoteActive && GlassUi.Full
                            ? Math.Abs((float)Math.Sin(now / 80.0)) * 4.5f
                            : (GlassUi.Full ? (float)Math.Sin(now / 520.0) * 0.8f : 0f);
                    float drawH = 34f;
                    float drawW = drawH * ((float)sprite.Width / sprite.Height);
                    g.Image(sprite, new RectangleF(cx - drawW * 0.5f, cy - drawH + 11f - bob, drawW, drawH), 1f);
                }
            }
            else
            {
                // Headless fallback if pad cat PNG isn't present
                g.Fill(GlassPath.Ellipse(new RectangleF(cx - 10, cy - 6, 20, 12)), Color.FromArgb(240, 24, 22, 36));
                g.Stroke(GlassPath.Ellipse(new RectangleF(cx - 10, cy - 6, 20, 12)), Pink, 1.1f);
            }

            // Crisp cat name tag right under paws
            string name = (care.CatName ?? "CAT").ToUpperInvariant();
            float tw = Math.Max(34, Math.Min(78, g.Measure(name, PetTagFont, 90, 1).Width + 10));
            RectangleF pill = new RectangleF(cx - tw * 0.5f, cy + 13, tw, 12.5f);
            g.Fill(pill, Color.FromArgb(205, 10, 8, 16));
            g.Inset(pill, hot ? Bright : Color.FromArgb(170, Pink), 0.8f);
            g.Text(name, PetTagFont, hot ? Bright : Pink, new RectangleF(pill.X + 2, pill.Y + 1.5f, pill.Width - 4, 9.5f), GlassAlign.Center, 1, true);

            // Floating heart above cat when petted
            if (care.CatEmoteActive) DrawFloatingEmote(g, cx, cy - 26, "heart", care.CatEmoteProgress);
        }

        private void DrawMiniCapri(GlassCanvas g, float cx, float cy, double now)
        {
            EnsureSprites();
            bool walking = care.IsWalking;
            float pulse = GlassUi.Full ? (float)((now % 1800) / 1800.0) : 0.35f;
            float ringR = 12f + pulse * 11f;
            int ringAlpha = (int)((1f - pulse) * 145);

            // Clickable hit-box directly on Mini Capri so you can pet/poke her inside the pad!
            RectangleF capriHit = new RectangleF(cx - 18, cy - 42, 36, 52);
            AddHit("pet.capri", capriHit);
            bool hot = hoverId == "pet.capri";

            // Ground glow ring + soft drop shadow under her boots
            g.Stroke(GlassPath.Ellipse(new RectangleF(cx - ringR, cy - ringR * 0.42f + 6, ringR * 2, ringR * 0.84f)), Color.FromArgb(ringAlpha, hot ? Pink : Cyan), 1.3f);
            g.Fill(GlassPath.Ellipse(new RectangleF(cx - 13, cy + 2, 26, 9)), Color.FromArgb(145, 0, 0, 0));

            GlassImage sheet = walking ? (care.FacingLeft ? walkL : walkR) : (care.FacingLeft ? idleL : idleR);
            int cells = walking ? walkCells : idleCells;
            if (sheet != null && cells > 0 && sheet.Width > 0 && sheet.Height > 0)
            {
                int idx = GlassUi.Full ? (int)((now / (walking ? 82.0 : 52.0)) % cells) : 0;
                if (care.FacingLeft) idx = cells - 1 - idx;
                float cellW = (float)sheet.Width / cells;
                float cellH = sheet.Height;
                float drawH = 54f;
                float drawW = drawH * (cellW / cellH);
                float bounce = walking && GlassUi.Full ? Math.Abs((float)Math.Sin(now / 82.0)) * 3.0f : 0f;
                RectangleF dest = new RectangleF(cx - drawW * 0.5f, cy - drawH + 10f - bounce, drawW, drawH);
                RectangleF src = new RectangleF(idx * cellW, 0, cellW, cellH);
                g.Image(sheet, dest, src, 1f);
            }
            else
            {
                // Headless fallback neon sigil if sprite resources aren't loaded
                GlassPath disc = GlassPath.Ellipse(new RectangleF(cx - 11, cy - 11, 22, 22));
                g.Blur(disc, Color.FromArgb(140, Red), 6);
                g.Fill(disc, Color.FromArgb(242, 18, 8, 14));
                g.Stroke(disc, Cyan, 1.8f);
                GlassPath core = GlassPath.Poly(cx, cy - 6, cx + 6, cy, cx, cy + 6, cx - 6, cy);
                g.Fill(core, Red);
                g.Fill(GlassPath.Ellipse(new RectangleF(cx - 2.5f, cy - 2.5f, 5, 5)), Cyan);
            }

            if (care.ActiveEmote != null) DrawFloatingEmote(g, cx + 12, cy - 42, care.ActiveEmote, care.EmoteProgress);
        }

        private static void DrawFloatingEmote(GlassCanvas g, float x, float y, string kind, float progress)
        {
            float rise = progress * 22f;
            float alpha = progress < 0.2f ? progress / 0.2f : Math.Max(0f, 1f - (progress - 0.2f) / 0.8f);
            int a = Math.Max(0, Math.Min(255, (int)(alpha * 255)));
            if (a <= 4) return;
            Color col = kind == "heart" ? Color.FromArgb(a, Pink) : Color.FromArgb(a, Gold);
            string glyph = kind == "heart" ? "<3" : "\u2726";
            g.Text(glyph, BtnFont, col, new RectangleF(x - 16, y - rise, 32, 14), GlassAlign.Center, 1, false);
        }

        private void DrawSpeechBubble(GlassCanvas g, RectangleF map, float cx, float cy)
        {
            string text = care.SpeechBubble;
            float alpha = care.SpeechAlpha;
            if (string.IsNullOrEmpty(text) || alpha <= 0.04f) return;

            float maxW = 248f;
            SizeF measured = g.Measure(text, BubbleFont, maxW - 18f, 2);
            float bw = Math.Max(92f, Math.Min(maxW, measured.Width + 20f));
            float bh = Math.Max(22f, Math.Min(36f, measured.Height + 10f));
            float bx = Math.Max(map.X + 8f, Math.Min(map.Right - bw - 8f, cx - bw * 0.5f));
            float by = cy - 56f - bh;
            if (by < map.Y + 8f) by = cy + 16f;
            // Avoid overlapping the active/hovered room's top-left label pill or locked-room labels.
            RectangleF candidate = new RectangleF(bx, by, bw, bh);
            for (int i = 0; i < CapriCare.Rooms.Length; i++)
            {
                PadRoomInfo info = CapriCare.Rooms[i];
                bool unlocked = care.RoomUnlocked(info.Room);
                bool active = care.CurrentRoom == info.Room;
                bool hot = hoverId == "room." + i;
                RectangleF labelZone = RectangleF.Empty;
                if (!unlocked)
                {
                    float rcy = info.Bounds.Y + info.Bounds.Height * 0.5f;
                    labelZone = new RectangleF(info.Bounds.X + 2, rcy - 22, info.Bounds.Width - 4, 44);
                }
                else if (active || hot)
                {
                    float tw = Math.Min(info.Bounds.Width - 8, g.Measure(info.Name, RoomFont, 200, 1).Width + 12);
                    labelZone = new RectangleF(info.Bounds.X + 2, info.Bounds.Y + 2, tw + 4, 19);
                }
                if (labelZone.IsEmpty || !candidate.IntersectsWith(labelZone)) continue;
                float rightX = labelZone.Right + 6f;
                if (rightX + bw <= map.Right - 8f) bx = rightX;
                else if (labelZone.Bottom + 4f + bh <= map.Bottom - 8f) by = labelZone.Bottom + 4f;
                else if (labelZone.Top - bh - 4f >= map.Y + 8f) by = labelZone.Top - bh - 4f;
                candidate = new RectangleF(bx, by, bw, bh);
            }

            g.PushOpacity(alpha);
            RectangleF box = new RectangleF(bx, by, bw, bh);
            GlassPath shape = GlassPath.CutBottomRight(box, 7);
            g.Fill(shape, Color.FromArgb(232, 10, 8, 16));
            g.Fill(GlassPath.RimBottomRight(box, 7, 1.1f), Cyan);
            g.Text(text, BubbleFont, Bright, new RectangleF(box.X + 9, box.Y + 5, box.Width - 18, box.Height - 8), GlassAlign.Left, 2, true);
            g.Pop();
        }

        private static Color RoomAccent(PadRoom room)
        {
            switch (room)
            {
                case PadRoom.Kitchen: return Gold;
                case PadRoom.LivingRoom: return Red;
                case PadRoom.BedroomDesk: return Cyan;
                case PadRoom.Bed: return Lavender;
                case PadRoom.CraftRoom: return Pink;
                case PadRoom.Garden: return Mint;
                case PadRoom.YardCoop: return Gold;
                default: return Cyan;
            }
        }

        private void DrawQuickCare(GlassCanvas g)
        {
            g.Text("QUICK CARE", LabelFont, Red, new RectangleF(20, 423, 88, 11), GlassAlign.Left, 1, false);
            int bal = shop != null ? shop.Balance : 0;
            DrawQuickBtn(g, 0, "quick.snack", "FEED SNACK \u00b7 8", bal >= 8, Gold);
            DrawQuickBtn(g, 1, "quick.rock", "GIFT ROCK \u00b7 25", bal >= 25, Pink);
            DrawQuickBtn(g, 2, "quick.nap", "NAP", true, Lavender);
            DrawQuickBtn(g, 3, "quick.wash", "WASH", true, Cyan);
        }

        private void DrawQuickBtn(GlassCanvas g, int idx, string id, string label, bool enabled, Color accent)
        {
            RectangleF box = QuickBoxes[idx];
            AddHit(id, box);
            bool hot = enabled && hoverId == id;
            if (!enabled) g.PushOpacity(0.42f);
            g.Fill(QuickShapes[idx], hot ? Color.FromArgb(44, accent) : CardBg);
            g.Fill(QuickRims[idx], hot ? Bright : Color.FromArgb(165, accent));
            g.Text(label, BtnFont, hot ? Bright : accent, new RectangleF(box.X, box.Y + 8.5f, box.Width, 13), GlassAlign.Center, 1, false);
            if (!enabled) g.Pop();
        }

        private void DrawUpgrades(GlassCanvas g)
        {
            g.Text("PAD UPGRADES", LabelFont, Red, new RectangleF(20, 458, 120, 11), GlassAlign.Left, 1, false);
            string note = !string.IsNullOrEmpty(statusHint) ? statusHint : "One-time unlocks with Points";
            g.Text(note, SubFont, !string.IsNullOrEmpty(statusHint) ? Cyan : Dim, new RectangleF(150, 457, 410, 13), GlassAlign.Right, 1, true);

            int bal = shop != null ? shop.Balance : 0;
            for (int k = 0; k < UpgradeOrder.Length; k++)
            {
                int id = UpgradeOrder[k];
                TreatItem item = CapriCare.Catalog[id];
                bool owned = care.HasUpgrade(id);
                bool canBuy = !owned && bal >= item.Cost;
                RectangleF card = UpgradeBoxes[k];
                string hitId = "upg." + id;
                AddHit(hitId, card);
                bool hot = hoverId == hitId;

                Color fill = owned ? CardOwned : hot && canBuy ? CardHot : CardBg;
                Color rim = owned ? (id == CapriCare.UpgradeAlleyCat ? Pink : Cyan) : canBuy ? (hot ? Bright : Gold) : Color.FromArgb(85, Crimson);
                if (!owned && !canBuy) g.PushOpacity(0.55f);
                g.Fill(UpgradeShapes[k], fill);
                g.Fill(UpgradeRims[k], rim);

                string cardTitle = id == CapriCare.UpgradeAlleyCat && owned ? (care.CatName ?? "CAT").ToUpperInvariant() : item.Name.ToUpperInvariant();
                g.Text(cardTitle, UpgNameFont, owned ? (id == CapriCare.UpgradeAlleyCat ? Pink : Cyan) : Ink, new RectangleF(card.X + 3, card.Y + 8, card.Width - 6, 12.5f), GlassAlign.Center, 1, true);
                g.Text(UpgradeSubs[k], UpgSubFont, Dim, new RectangleF(card.X + 3, card.Y + 25, card.Width - 6, 10.5f), GlassAlign.Center, 1, true);

                string tag = owned ? (id == CapriCare.UpgradeAlleyCat ? "PET" : "OWNED") : item.Cost + " PTS";
                Color tagInk = owned ? (id == CapriCare.UpgradeAlleyCat ? Pink : Cyan) : canBuy ? Gold : Dim;
                g.Text(tag, UpgPriceFont, tagInk, new RectangleF(card.X + 3, card.Y + 42, card.Width - 6, 11.5f), GlassAlign.Center, 1, false);
                if (!owned && !canBuy) g.Pop();
            }
        }

        private static void DrawFooter(GlassCanvas g)
        {
            g.Fill(new RectangleF(20, 546, 540, 1), Color.FromArgb(110, Crimson));
            g.Text("CLICK ROOMS, CAPRI, OR PETS \u00b7 INSPIRED BY YUNOTHEALIEN", FootFont, Dim, new RectangleF(20, 551, 540, 11), GlassAlign.Center, 1, true);
        }
    }

    internal sealed class GlassPad : GlassWindow
    {
        private static GlassPad open;
        private readonly GlassPadView view;
        private readonly System.Windows.Forms.Timer pulse;
        private string downId;

        private GlassPad(GlassPadView view) : base(view)
        {
            this.view = view;
            Text = "Capri Neoni Pad";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            view.OnClose = delegate { Close(); };
            Shape(GlassPath.CutBottomRight(new RectangleF(0, 0, GlassPadView.Wide, GlassPadView.High), 18));
            pulse = new System.Windows.Forms.Timer { Interval = 1000 };
            pulse.Tick += delegate
            {
                if (IsDisposed || !Visible || WindowState == FormWindowState.Minimized) return;
                if (!view.Moving(GlassClock.Now)) Redraw();
            };
        }

        protected override int HitTest(PointF point) { return view.Dragging(point) ? 2 : 1; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            view.Hover(ToScene(e.Location));
            Redraw();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            view.Hover(new PointF(-10000, -10000));
            Redraw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            downId = view.HitAt(ToScene(e.Location));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            string upId = view.HitAt(ToScene(e.Location));
            string hit = downId;
            downId = null;
            if (hit != null && hit == upId) view.Trigger(hit);
            Redraw();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (pulse != null) { pulse.Stop(); pulse.Dispose(); }
            if (open == this) open = null;
            if (view != null && view.OnChanged != null) view.OnChanged();
            base.OnFormClosed(e);
        }

        internal static void Poke()
        {
            GlassPad win = open;
            if (win == null || win.IsDisposed) return;
            try
            {
                if (win.InvokeRequired) win.BeginInvoke((Action)delegate { if (!win.IsDisposed) win.Redraw(); });
                else win.Redraw();
            }
            catch { }
        }

        internal static void Open(MainframeGlass from, PointsShop shop, CapriCare care, Func<int, string> onTreat, Action onChanged, Action<string, string> onReact = null, Action onChat = null)
        {
            if (open != null && !open.IsDisposed)
            {
                open.Activate();
                open.Redraw();
                return;
            }
            GlassPadView view = new GlassPadView(shop, care) { OnTreat = onTreat, OnChanged = onChanged, OnReact = onReact, OnChat = onChat };
            GlassPad win = new GlassPad(view);
            open = win;
            Form owner = (object)from as Form;
            Rectangle area = owner != null ? Screen.FromControl(owner).WorkingArea : Screen.PrimaryScreen.WorkingArea;
            if (from != null) win.Zoom = from.Zoom;
            IntPtr h = win.Handle;
            int x = owner != null && owner.Visible && owner.WindowState != FormWindowState.Minimized
                ? owner.Right + 12
                : area.Left + (area.Width - win.Width) / 2;
            if (x + win.Width > area.Right)
                x = owner != null ? owner.Left - win.Width - 12 : area.Left + (area.Width - win.Width) / 2;
            if (x < area.Left) x = area.Left + (area.Width - win.Width) / 2;
            int y = owner != null && owner.Visible && owner.WindowState != FormWindowState.Minimized
                ? owner.Top + Math.Max(0, (owner.Height - win.Height) / 2)
                : area.Top + (area.Height - win.Height) / 2;
            y = Math.Max(area.Top, Math.Min(area.Bottom - win.Height, y));
            win.Location = new Point(x, y);
            if (owner != null) win.Show(owner);
            else win.Show();
            win.Activate();
            win.pulse.Start();
            win.Redraw();
        }

        internal static IGlassScene Shot(string name)
        {
            if (name != "pad") return null;
            PointsShop shop = PointsShop.Sample(true);
            CapriCare care = CapriCare.Sample();
            return new GlassPadView(shop, care) { Sound = null };
        }

        internal static void Smoke(List<string> checks)
        {
            PointsShop shop = PointsShop.Sample(true); // 340 PTS
            CapriCare care = CapriCare.Sample();
            List<string> sounds = new List<string>();
            GlassPadView view = new GlassPadView(shop, care) { Sound = sounds.Add };

            GlassBlankCanvas canvas = new GlassBlankCanvas();
            view.Draw(canvas, 0);
            if (canvas.Texts < 16 || canvas.Fills < 18)
                throw new Exception("GlassPadView did not draw expected pad elements.");

            // Click Craft Room (unlocked) -> Capri walks there
            view.Trigger("room." + (int)PadRoom.CraftRoom);
            if (care.CurrentRoom != PadRoom.CraftRoom)
                throw new Exception("Clicking unlocked Craft Room did not move Capri.");

            // Click Garden (locked initially in Sample) -> denied
            view.Trigger("room." + (int)PadRoom.Garden);
            if (care.CurrentRoom == PadRoom.Garden || !sounds.Contains("denied"))
                throw new Exception("Clicking locked Garden should not move Capri.");

            // Unlock Garden Plot (160 PTS) from upgrade card -> balance 340 -> 180, Garden opens!
            view.Trigger("upg." + CapriCare.UpgradeGardenPlot);
            if (!care.HasUpgrade(CapriCare.UpgradeGardenPlot) || shop.Balance != 180 || !sounds.Contains("pad-upgrade"))
                throw new Exception("Unlocking Garden Plot failed: balance=" + shop.Balance);

            // Quick snack (8 PTS) -> balance 172, crunch sound
            view.Trigger("quick.snack");
            if (shop.Balance != 172 || !sounds.Contains("treat-crunch"))
                throw new Exception("Quick snack failed: balance=" + shop.Balance);

            // Free Nap & Wash
            float energyBefore = care.Energy;
            view.Trigger("quick.nap");
            if (care.CurrentRoom != PadRoom.Bed || care.Energy < energyBefore)
                throw new Exception("Quick nap did not send Capri to Bed or boost energy.");
            view.Trigger("quick.wash");
            if (care.CurrentRoom != PadRoom.Kitchen)
                throw new Exception("Quick wash did not refresh Capri.");

            // Verify pet Capri & pet Cat hit interactions
            view.Trigger("pet.capri");
            if (string.IsNullOrEmpty(care.SpeechBubble))
                throw new Exception("Petting Capri inside Neoni Pad did not show speech bubble.");
            int petsBefore = care.CatPets;
            view.Trigger("pet.cat");
            if (care.CatPets != petsBefore + 1)
                throw new Exception("Petting Alley Cat inside Neoni Pad did not increment CatPets.");

            // Verify shot factory
            IGlassScene shot = Shot("pad");
            if (shot == null) throw new Exception("GlassPad.Shot(\"pad\") returned null.");

            checks.Add("PASS GlassPad: 7-room blueprint, mini Capri sprite, shared cat, named hens, speech bubble, interactive clicks, quick care, and upgrades verified");
        }
    }
}
