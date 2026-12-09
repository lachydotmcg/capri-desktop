// Inspired by YunoTheAlien's Tamagotchi & Neoni companion concepts.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
#if CROSS
using Preferences = CapriDesktop.Settings;
#endif

namespace CapriDesktop
{
    internal enum TreatKind { Food, Gift, Upgrade }

    internal enum PadRoom
    {
        Kitchen = 0,
        LivingRoom = 1,
        BedroomDesk = 2,
        Bed = 3,
        CraftRoom = 4,
        Garden = 5,
        YardCoop = 6
    }

    internal sealed class TreatItem
    {
        internal readonly int Id;
        internal readonly string Name;
        internal readonly TreatKind Kind;
        internal readonly int Cost;
        internal readonly float Fullness, Mood, Energy;
        internal readonly string EffectTag;
        internal readonly string Sfx;
        internal readonly bool HeartEmote;
        internal readonly PadRoom TargetRoom;
        internal readonly string[] Lines;
        internal readonly string[] BribeLines;

        internal TreatItem(int id, string name, TreatKind kind, int cost, float fullness, float mood, float energy,
            string effectTag, string sfx, bool heartEmote, PadRoom targetRoom, string[] lines, string[] bribeLines = null)
        {
            Id = id;
            Name = name;
            Kind = kind;
            Cost = cost;
            Fullness = fullness;
            Mood = mood;
            Energy = energy;
            EffectTag = effectTag;
            Sfx = sfx;
            HeartEmote = heartEmote;
            TargetRoom = targetRoom;
            Lines = lines;
            BribeLines = bribeLines;
        }
    }

    internal sealed class PadRoomInfo
    {
        internal readonly PadRoom Room;
        internal readonly string Name;
        internal readonly RectangleF Bounds;
        internal readonly PointF Anchor;
        internal readonly int UpgradeId;
        internal readonly string[] Activities;
        internal readonly string[] UpgradedActivities;

        internal PadRoomInfo(PadRoom room, string name, RectangleF bounds, PointF anchor, int upgradeId,
            string[] activities, string[] upgradedActivities = null)
        {
            Room = room;
            Name = name;
            Bounds = bounds;
            Anchor = anchor;
            UpgradeId = upgradeId;
            Activities = activities;
            UpgradedActivities = upgradedActivities;
        }
    }

    internal struct CareReaction
    {
        internal int TreatId;
        internal string Line;
        internal string Sfx;
        internal string Emote;
        internal bool WasBribe;
    }

    internal static class TreatSfx
    {
        private const double TwoPi = Math.PI * 2.0;

        internal static short[] Make(string cue)
        {
            int rate = Sfx.Rate;
            if (cue == "treat-crunch") return Crunch(rate);
            if (cue == "treat-sparkle") return Sparkle(rate);
            if (cue == "treat-rock") return Rock(rate);
            if (cue == "pad-upgrade") return Upgrade(rate);
            return null;
        }

        private static short Clamp(double v)
        {
            int s = (int)Math.Round(v * 32767.0);
            if (s > short.MaxValue) return short.MaxValue;
            if (s < short.MinValue) return short.MinValue;
            return (short)s;
        }

        private static short[] Crunch(int rate)
        {
            int n = rate * 240 / 1000;
            short[] buf = new short[n];
            uint rng = 0xC40C1E21u;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                double bite1 = t < 0.09 ? Math.Exp(-t * 48.0) * (noise * 0.72 + Math.Sin(TwoPi * 740.0 * t) * 0.28) : 0;
                double t2 = t - 0.095;
                double bite2 = t2 >= 0 ? Math.Exp(-t2 * 44.0) * (noise * 0.68 + Math.Sin(TwoPi * 890.0 * t2) * 0.32) : 0;
                double pop = Math.Exp(-t * 26.0) * Math.Sin(TwoPi * (520.0 + t * 900.0) * t) * 0.28;
                buf[i] = Clamp((bite1 * 0.72 + bite2 * 0.78 + pop) * 0.65);
            }
            return buf;
        }

        private static short[] Sparkle(int rate)
        {
            double[] notes = { 659.25, 880.00, 1046.50, 1318.51 };
            double step = 0.065;
            int n = (int)(rate * (notes.Length * step + 0.32));
            short[] buf = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double mix = 0;
                for (int k = 0; k < notes.Length; k++)
                {
                    double start = k * step;
                    if (t < start) break;
                    double dt = t - start;
                    double env = Math.Min(1.0, dt * 160.0) * Math.Exp(-dt * (k == notes.Length - 1 ? 5.5 : 9.0));
                    double f = notes[k];
                    mix += (Math.Sin(TwoPi * f * dt) * 0.64 + Math.Sin(TwoPi * f * 2.0 * dt) * 0.28 + Math.Sin(TwoPi * f * 3.0 * dt) * 0.08) * env * 0.34;
                }
                buf[i] = Clamp(Math.Tanh(mix * 1.1) * 0.72);
            }
            return buf;
        }

        private static short[] Rock(int rate)
        {
            int n = rate * 170 / 1000;
            short[] buf = new short[n];
            uint rng = 0x570AE11Eu;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                rng = rng * 1664525u + 1013904223u;
                double noise = ((rng >> 16) / 32768.0) - 1.0;
                double thud = Math.Exp(-t * 36.0) * Math.Sin(TwoPi * (150.0 * Math.Exp(-t * 14.0) + 58.0) * t);
                double clack = Math.Exp(-t * 95.0) * (noise * 0.45 + Math.Sin(TwoPi * 410.0 * t) * 0.55);
                buf[i] = Clamp((thud * 0.78 + clack * 0.42) * 0.66);
            }
            return buf;
        }

        private static short[] Upgrade(int rate)
        {
            double[] notes = { 392.00, 493.88, 587.33, 783.99, 987.77 };
            double step = 0.072;
            int n = (int)(rate * (notes.Length * step + 0.48));
            short[] buf = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate;
                double mix = Math.Exp(-t * 3.2) * Math.Sin(TwoPi * 196.0 * t) * 0.28;
                for (int k = 0; k < notes.Length; k++)
                {
                    double start = k * step;
                    if (t < start) break;
                    double dt = t - start;
                    double env = Math.Min(1.0, dt * 150.0) * Math.Exp(-dt * (k == notes.Length - 1 ? 3.8 : 7.0));
                    double f = notes[k];
                    mix += (Math.Sin(TwoPi * f * dt) * 0.60 + Math.Sin(TwoPi * f * 2.0 * dt) * 0.28) * env * 0.32;
                }
                buf[i] = Clamp(Math.Tanh(mix * 1.15) * 0.76);
            }
            return buf;
        }
    }

    internal sealed class CapriCare
    {
        internal const int FoodCount = 6;
        internal const int GiftFirst = 6;
        internal const int GiftCount = 5;
        internal const int UpgradeFirst = 11;
        internal const int UpgradeCount = 5;
        internal const int TotalItems = 16;

        internal const int UpgradeMiniFridge = 11;
        internal const int UpgradeCozyLamp = 12;
        internal const int UpgradeGardenPlot = 13;
        internal const int UpgradeBackyardCoop = 14;
        internal const int UpgradeAlleyCat = 15;

        internal static readonly string[] DefaultCatNames = { "Static", "Pixel", "Mochi", "Byte", "Glitch", "Boba" };
        internal static readonly string[] DefaultChickenNames = { "Nugget", "Byte", "Ramen" };
        internal static readonly string[] PetCapriLines =
        {
            "Heh, hey! Careful, you'll mess up my hair.",
            "Okay fine, headpats accepted.",
            "I'm literally vibing right here, choom.",
            "Poke me again and I'm stealing your snacks.",
            "Morale boosted by twelve percent!"
        };

        internal static readonly string[] BribeGeneric =
        {
            "Ugh, fine. You're lucky snacks work on me. Truce.",
            "Oh, so you think you can bribe me? ...Okay, it worked. Hand it over.",
            "I was STILL mad, for the record. Mostly. Fine, we're cool."
        };

        internal static readonly TreatItem[] Catalog =
        {
            // Foods (0..5)
            new TreatItem(0, "Snack", TreatKind.Food, 8, 14, 4, 2, "+14 FULL · +4 MOOD", "treat-crunch", false, PadRoom.Kitchen,
                new[] { "Ooh, pocket snack! Don't mind if I do.", "Crunchy. Approved. Keep 'em coming.", "Emergency snack acquired. Crisis averted." },
                new[] { "A snack bribe? Bold move. ...Fine, truce.", "Ugh, I was trying to stay mad. Crunchy truce accepted." }),
            new TreatItem(1, "Iced Drink", TreatKind.Food, 10, 12, 6, 10, "+12 FULL · +10 ENER", "treat-crunch", false, PadRoom.Kitchen,
                new[] { "Ice-cold caffeine! My circuits are singing.", "Sipping at maximum speed. Thank you!", "Zero lag now. Hydration achieved." },
                new[] { "Bribing me with an iced drink is unfair. ...We're good.", "Cold drink, warm truce. You win this round." }),
            new TreatItem(2, "Spicy Nuggies", TreatKind.Food, 15, 24, 10, 4, "+24 FULL · +10 MOOD", "treat-crunch", false, PadRoom.Kitchen,
                new[] { "SPICY NUGGIES! You actually know the way to my heart.", "Crispy, spicy, zero notes. Ten out of ten.", "Oh yeah, these are disappearing in three seconds flat." },
                new[] { "Spicy nuggies?! Okay, grudge totally deleted.", "That is top-tier bribery. Fine, I forgive you." }),
            new TreatItem(3, "Sweet Treat", TreatKind.Food, 18, 16, 16, 6, "+16 FULL · +16 MOOD", "treat-sparkle", true, PadRoom.Kitchen,
                new[] { "Sugar rush incoming! Look how shiny this is!", "Best dessert on the whole desktop. Thank you!", "Sweet treat secured. Mood meter just broke." },
                new[] { "A sweet treat to say sorry? ...Okay, you're forgiven.", "Fine! You can't stay grumpy with frosting on your face." }),
            new TreatItem(4, "Ramen Bowl", TreatKind.Food, 22, 34, 12, 8, "+34 FULL · +12 MOOD", "treat-crunch", true, PadRoom.Kitchen,
                new[] { "Steaming hot ramen! This hits so good.", "Extra broth, perfect noodles. You spoiled me.", "Real comfort food right here. Slurp time." },
                new[] { "Okay, hot ramen is an instant peace treaty. Truce!", "You brought ramen? Alright, alright, I'm not mad anymore." }),
            new TreatItem(5, "Proper Meal", TreatKind.Food, 28, 42, 14, 12, "+42 FULL · +12 ENER", "treat-crunch", true, PadRoom.Kitchen,
                new[] { "A full proper meal?! Look at you taking care of me.", "Five-star dining right here on your screen. Delicious.", "Full battery, full belly. I'm unstoppable now!" },
                new[] { "A whole proper meal as an apology? Instant forgiveness.", "Fine, you completely won me back. Pull up a chair." }),

            // Gifts (6..10)
            new TreatItem(6, "Pet Rock", TreatKind.Gift, 25, 0, 12, 0, "+12 MOOD · DEADPAN", "treat-rock", false, PadRoom.LivingRoom,
                new[] { "...It's a rock. I'm naming him Dwayne. He lives on my desk now.", "A literal rock. Zero maintenance, strong opinions. Honestly? Iconic.", "Thank you for this very quiet, very heavy friend. I will cherish him." },
                new[] { "You're bribing me with a rock. ...Somehow that's so absurd I'm not mad anymore.", "A peace-offering rock. Bold. Weird. Accepted." }),
            new TreatItem(7, "Neon Trinket", TreatKind.Gift, 50, 0, 20, 4, "+20 MOOD · +4 ENER", "treat-sparkle", false, PadRoom.LivingRoom,
                new[] { "Ooh, glowy! This is going straight on the shelf.", "Peak cyber-aesthetic. Look how it catches the light!", "Shiny neon loot! You've got great taste." },
                new[] { "Shiny neon peace offering? Yeah, okay, I forgive you.", "Distracting me with glowing loot? Classic. It worked." }),
            new TreatItem(8, "Digital Flowers", TreatKind.Gift, 75, 0, 26, 6, "+26 MOOD · +6 ENER", "treat-sparkle", true, PadRoom.LivingRoom,
                new[] { "Digital flowers! They never even wilt. That's actually super sweet.", "Aww, look at the little pixel petals! Thank you!", "Okay, my whole room feels brighter already." },
                new[] { "Flowers?! Okay fine, you're forgiven. Don't push your luck!", "Pixel flowers for a truce... alright, that's pretty sweet." }),
            new TreatItem(9, "Plushie", TreatKind.Gift, 100, 0, 34, 10, "+34 MOOD · +10 ENER", "treat-sparkle", true, PadRoom.Bed,
                new[] { "A PLUSHIE!! Look how squishable it is! Never letting go.", "Instant favourite. He's sitting right next to my monitor forever.", "Maximum cozy achieved! Thank you so much!" },
                new[] { "A plushie apology?! Okay, all is forgiven immediately.", "I literally cannot stay upset while holding this plushie." }),
            new TreatItem(10, "Mystery Box", TreatKind.Gift, 120, 10, 38, 12, "+38 MOOD · SURPRISE", "treat-sparkle", true, PadRoom.LivingRoom,
                new[] { "MYSTERY BOX! Ooh—glitter, stickers, AND a secret snack?! Jackpot!", "I love surprises! Wait—this box has way cooler loot than I expected!", "Unboxing time! Ten out of ten mystery haul!" },
                new[] { "A whole Mystery Box truce?! Alright, you're completely off the hook!", "Curiosity beat my grudge. Truce!" }),

            // Pad Upgrades (11..14, one-time unlock)
            new TreatItem(11, "Mini Fridge", TreatKind.Upgrade, 90, 12, 18, 6, "KITCHEN UPGRADE", "pad-upgrade", true, PadRoom.Kitchen,
                new[] { "Mini Fridge installed! Midnight snacks are now two steps away.", "Fully stocked cyber mini fridge! Kitchen just leveled up." }),
            new TreatItem(12, "Cozy Lamp", TreatKind.Upgrade, 110, 0, 24, 12, "LIVING ROOM GLOW", "pad-upgrade", true, PadRoom.LivingRoom,
                new[] { "Warm amber Cozy Lamp is on! The whole pad feels ten times cozier.", "Perfect ambient lighting. Living Room vibes are immaculate now." }),
            new TreatItem(13, "Garden Plot", TreatKind.Upgrade, 160, 8, 28, 10, "UNLOCKS GARDEN", "pad-upgrade", true, PadRoom.Garden,
                new[] { "Garden Plot unlocked! Time to grow some glowing rooftop herbs.", "I have my own little rooftop garden now! Come check it out in Neoni Pad." }),
            new TreatItem(14, "Backyard Coop", TreatKind.Upgrade, 220, 10, 34, 10, "UNLOCKS YARD COOP", "pad-upgrade", true, PadRoom.YardCoop,
                new[] { "Backyard Coop unlocked! Meet Nugget, Byte, and Ramen — or ask me to rename them!", "Fresh coop in the yard! Three chaotic little hens moved right in." }),
            new TreatItem(15, "Alley Cat", TreatKind.Upgrade, 140, 0, 36, 10, "ADOPT A CAT", "pad-upgrade", true, PadRoom.LivingRoom,
                new[] { "Wait, we adopted a stray cat?! Come pet them — or tell me what we should name our little gremlin!", "A neon stray cat moved into the pad! Let's raise them together!" })
        };

        // Blueprint room layout coordinates in GlassPadView space (blueprint box: x=20..560, y=96..348)
        internal static readonly PadRoomInfo[] Rooms =
        {
            new PadRoomInfo(PadRoom.Kitchen, "KITCHEN", new RectangleF(52, 125, 151, 111), new PointF(128, 186), -1,
                new[] { "Making instant noodles", "Brewing iced tea", "Checking the snack cupboard" },
                new[] { "Raiding the mini fridge", "Grabbing a chilled drink", "Stocking the mini fridge" }),
            new PadRoomInfo(PadRoom.LivingRoom, "LIVING ROOM", new RectangleF(52, 237, 151, 117), new PointF(126, 294), -1,
                new[] { "Vibing on the couch", "Listening to lo-fi synth", "Admiring her trinkets" },
                new[] { "Lounging under the cozy lamp", "Reading by warm lamp glow", "Chilling in golden light" }),
            new PadRoomInfo(PadRoom.BedroomDesk, "DESK", new RectangleF(205, 260, 65, 94), new PointF(238, 314), -1,
                new[] { "Coding at her desk", "Tuning her synth playlists", "Organizing neon folders" }),
            new PadRoomInfo(PadRoom.Bed, "BED", new RectangleF(271, 260, 62, 94), new PointF(302, 306), -1,
                new[] { "Curled up for a power nap", "Recharging her batteries", "Daydreaming in cozy mode" }),
            new PadRoomInfo(PadRoom.CraftRoom, "CRAFT ROOM", new RectangleF(334, 191, 87, 108), new PointF(378, 248), -1,
                new[] { "Sketching in the craft room", "Soldering a tiny gadget", "Painting pixel stickers" }),
            new PadRoomInfo(PadRoom.Garden, "GARDEN", new RectangleF(466, 121, 77, 72), new PointF(504, 157), UpgradeGardenPlot,
                new[] { "Watering neon herbs", "Tending garden sprouts", "Catching a fresh breeze" }),
            new PadRoomInfo(PadRoom.YardCoop, "YARD COOP", new RectangleF(444, 291, 99, 94), new PointF(494, 338), UpgradeBackyardCoop,
                new[] { "Checking on the hens", "Tossing seeds in the coop", "Chatting with the backyard flock" })
        };

        [DataContract]
        private sealed class StoredState
        {
            [DataMember] public float Fullness = 74f;
            [DataMember] public float Mood = 80f;
            [DataMember] public float Energy = 82f;
            [DataMember] public int[] Counts;
            [DataMember] public int LastFedId = -1;
            [DataMember] public long LastFedAtUtc;
            [DataMember] public int LastGiftId = -1;
            [DataMember] public long LastGiftAtUtc;
            [DataMember] public int Room = (int)PadRoom.LivingRoom;
            [DataMember] public string CatName;
            [DataMember] public float CatMood = 84f;
            [DataMember] public int CatPets;
            [DataMember] public string[] ChickenNames;
            [DataMember] public int EggsCollected;
            [DataMember] public int HerbsHarvested;
        }

        internal static CapriCare Active;

        private readonly string filePath;
        private readonly Func<DateTimeOffset> clock;
        private readonly Random rng;
        private readonly int[] counts = new int[TotalItems];
        private readonly string[] chickenNames = { "Nugget", "Byte", "Ramen" };
        private double wanderTimer = 14.0;
        private double catWanderTimer = 9.0;
        private double saveTimer = 0.0;
        private double speechLeft = 0.0;
        private double emoteLeft = 0.0;
        private bool dirty;

        internal float Fullness { get; private set; }
        internal float Mood { get; private set; }
        internal float Energy { get; private set; }
        internal PadRoom CurrentRoom { get; private set; }
        internal float X { get; private set; }
        internal float Y { get; private set; }
        internal float TargetX { get; private set; }
        internal float TargetY { get; private set; }
        internal bool FacingLeft { get; private set; }
        internal bool IsWalking { get { return Math.Abs(TargetX - X) > 0.5f || Math.Abs(TargetY - Y) > 0.5f; } }
        internal string ActivityText { get; private set; }
        internal string LastReaction { get; private set; }
        internal string LastEventNote { get; private set; }
        internal string SpeechBubble { get { return speechLeft > 0.05 ? speechLine : null; } }
        internal float SpeechAlpha { get { return speechLeft <= 0 ? 0f : speechLeft < 0.7 ? (float)(speechLeft / 0.7) : 1f; } }
        internal string ActiveEmote { get { return emoteLeft > 0.05 ? emoteKind : null; } }
        internal float EmoteProgress { get { return emoteLeft <= 0 ? 1f : (float)Math.Max(0, Math.Min(1, 1.0 - emoteLeft / 1.4)); } }
        private string speechLine;
        private string emoteKind;

        // Shared Alley Cat state (unlocked by UpgradeAlleyCat)
        internal bool HasCat { get { return HasUpgrade(UpgradeAlleyCat); } }
        internal string CatName { get; private set; }
        internal float CatMood { get; private set; }
        internal int CatPets { get; private set; }
        internal PadRoom CatRoom { get; private set; }
        internal float CatX { get; private set; }
        internal float CatY { get; private set; }
        internal float CatTargetX { get; private set; }
        internal float CatTargetY { get; private set; }
        internal bool CatFacingLeft { get; private set; }
        internal bool CatWalking { get { return HasCat && (Math.Abs(CatTargetX - CatX) > 0.5f || Math.Abs(CatTargetY - CatY) > 0.5f); } }
        internal float CatEmoteProgress { get { return catEmoteLeft <= 0 ? 1f : (float)Math.Max(0, Math.Min(1, 1.0 - catEmoteLeft / 1.4)); } }
        internal bool CatEmoteActive { get { return catEmoteLeft > 0.05; } }
        private double catEmoteLeft = 0.0;

        // Capri-named Backyard Chickens & Garden harvest counters
        internal string[] ChickenNames { get { return chickenNames; } }
        internal int EggsCollected { get; private set; }
        internal int HerbsHarvested { get; private set; }

        internal int LastFedId { get; private set; }
        internal long LastFedAtUtc { get; private set; }
        internal int LastGiftId { get; private set; }
        internal long LastGiftAtUtc { get; private set; }

        internal CapriCare(string filePath = null, Func<DateTimeOffset> clock = null, Random rng = null)
        {
            this.filePath = filePath;
            this.clock = clock ?? delegate { return DateTimeOffset.UtcNow; };
            this.rng = rng ?? new Random();
            Fullness = 74f;
            Mood = 80f;
            Energy = 82f;
            CatName = DefaultCatNames[this.rng.Next(DefaultCatNames.Length)];
            CatMood = 86f;
            LastFedId = -1;
            LastGiftId = -1;
            CurrentRoom = PadRoom.LivingRoom;
            CatRoom = PadRoom.LivingRoom;
            Load();
            PadRoomInfo info = RoomInfo(CurrentRoom);
            X = TargetX = info.Anchor.X;
            Y = TargetY = info.Anchor.Y;
            PadRoomInfo catInfo = RoomInfo(CatRoom);
            CatX = CatTargetX = catInfo.Anchor.X + 26f;
            CatY = CatTargetY = catInfo.Anchor.Y + 12f;
            ActivityText = PickActivity(CurrentRoom);
        }

        internal static PadRoomInfo RoomInfo(PadRoom room)
        {
            int idx = (int)room;
            if (idx < 0 || idx >= Rooms.Length) idx = (int)PadRoom.LivingRoom;
            return Rooms[idx];
        }

        internal int CountOf(int treatId)
        {
            return treatId >= 0 && treatId < counts.Length ? counts[treatId] : 0;
        }

        internal bool HasUpgrade(int upgradeId)
        {
            return upgradeId >= UpgradeFirst && upgradeId < TotalItems && counts[upgradeId] > 0;
        }

        internal bool RoomUnlocked(PadRoom room)
        {
            PadRoomInfo info = RoomInfo(room);
            return info.UpgradeId < 0 || HasUpgrade(info.UpgradeId);
        }

        internal string FavouriteGiftName
        {
            get
            {
                int bestId = -1, bestCount = 0;
                for (int i = GiftFirst; i < GiftFirst + GiftCount; i++)
                {
                    if (counts[i] > bestCount) { bestCount = counts[i]; bestId = i; }
                }
                return bestId >= 0 ? Catalog[bestId].Name : null;
            }
        }

        internal int FavouriteGiftCount
        {
            get
            {
                int bestCount = 0;
                for (int i = GiftFirst; i < GiftFirst + GiftCount; i++)
                    if (counts[i] > bestCount) bestCount = counts[i];
                return bestCount;
            }
        }

        internal string LastFedName
        {
            get { return LastFedId >= 0 && LastFedId < TotalItems ? Catalog[LastFedId].Name : null; }
        }

        internal static float ClampNeed(float value, float min = 15f)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 75f;
            return Math.Max(min, Math.Min(100f, value));
        }

        private string PickActivity(PadRoom room)
        {
            PadRoomInfo info = RoomInfo(room);
            bool upgraded = (room == PadRoom.Kitchen && HasUpgrade(UpgradeMiniFridge))
                || (room == PadRoom.LivingRoom && HasUpgrade(UpgradeCozyLamp));
            string[] pool = upgraded && info.UpgradedActivities != null && info.UpgradedActivities.Length > 0
                ? info.UpgradedActivities
                : info.Activities;
            return pool[rng.Next(pool.Length)];
        }

        internal void ShowBubble(string line, string emote = null, double seconds = 5.2)
        {
            if (!string.IsNullOrEmpty(line))
            {
                speechLine = line;
                speechLeft = seconds;
            }
            if (!string.IsNullOrEmpty(emote))
            {
                emoteKind = emote;
                emoteLeft = 1.4;
            }
        }

        internal bool SendTo(PadRoom room)
        {
            if (!RoomUnlocked(room)) return false;
            CurrentRoom = room;
            PadRoomInfo info = RoomInfo(room);
            TargetX = info.Anchor.X;
            TargetY = info.Anchor.Y;
            if (Math.Abs(TargetX - X) > 1f) FacingLeft = TargetX < X;
            ActivityText = PickActivity(room);
            wanderTimer = 26.0 + rng.Next(12);
            if (HasCat && rng.Next(3) != 0) SendCatNear(room);
            dirty = true;
            Save();
            return true;
        }

        private void SendCatNear(PadRoom room)
        {
            if (!RoomUnlocked(room)) room = PadRoom.LivingRoom;
            CatRoom = room;
            PadRoomInfo info = RoomInfo(room);
            float ox = room == PadRoom.Bed || room == PadRoom.BedroomDesk ? -14f : 24f;
            float oy = 12f;
            CatTargetX = Math.Max(info.Bounds.X + 14f, Math.Min(info.Bounds.Right - 14f, info.Anchor.X + ox));
            CatTargetY = Math.Max(info.Bounds.Y + 16f, Math.Min(info.Bounds.Bottom - 14f, info.Anchor.Y + oy));
            if (Math.Abs(CatTargetX - CatX) > 1f) CatFacingLeft = CatTargetX < CatX;
            catWanderTimer = 14.0 + rng.Next(12);
        }

        internal static string CleanPetName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim().Trim('"', '\'', '.', '!', '?');
            if (s.Length > 18) s = s.Substring(0, 18).Trim();
            return string.IsNullOrWhiteSpace(s) ? null : s;
        }

        internal string PetCapri()
        {
            Mood = ClampNeed(Mood + 3f);
            string line = PetCapriLines[rng.Next(PetCapriLines.Length)];
            LastReaction = line;
            LastEventNote = "User just petted Capri inside Neoni Pad.";
            ShowBubble(line, "heart", 4.8);
            dirty = true;
            Save();
            return line;
        }

        internal string PetCat()
        {
            if (!HasCat) return "Adopt the Alley Cat below first!";
            SendTo(CatRoom);
            CatPets++;
            CatMood = ClampNeed(CatMood + 12f);
            Mood = ClampNeed(Mood + 6f);
            catEmoteLeft = 1.4;
            string[] lines =
            {
                CatName + " is purring like an overclocked GPU!",
                "Aww, " + CatName + " literally just headbutted your cursor.",
                CatName + " approves of the chin scratches. Best cat ever.",
                "Look at " + CatName + " curling up! We're raising a legend."
            };
            string line = lines[rng.Next(lines.Length)];
            ActivityText = "Hanging with " + CatName;
            LastReaction = line;
            LastEventNote = "User petted " + CatName + " the cat (total pets: " + CatPets + ").";
            ShowBubble(line, "heart", 5.2);
            dirty = true;
            Save();
            return line;
        }

        internal string NameCat(string name)
        {
            string clean = CleanPetName(name);
            if (clean == null) return null;
            CatName = clean;
            string line = "Locked in! Our cat is named " + CatName + " now!";
            ActivityText = "Vibing with " + CatName;
            LastReaction = line;
            LastEventNote = "Named the Neoni Pad cat " + CatName + ".";
            ShowBubble(line, "heart", 5.8);
            dirty = true;
            Save();
            return line;
        }

        internal string NameChicken(int index, string name)
        {
            string clean = CleanPetName(name);
            if (clean == null) return null;
            if (index < 0 || index >= chickenNames.Length) index = rng.Next(chickenNames.Length);
            chickenNames[index] = clean;
            string line = "Hen #" + (index + 1) + " is now " + clean + "! Best coop on the block.";
            LastReaction = line;
            LastEventNote = "Named backyard chicken #" + (index + 1) + " " + clean + ".";
            ShowBubble(line, "sparkle", 5.8);
            dirty = true;
            Save();
            return line;
        }

        internal string CheckCoop()
        {
            if (!RoomUnlocked(PadRoom.YardCoop)) return "Unlock Backyard Coop below first!";
            SendTo(PadRoom.YardCoop);
            EggsCollected++;
            Mood = ClampNeed(Mood + 6f);
            string a = chickenNames[0], b = chickenNames[1], c = chickenNames[2];
            string[] lines =
            {
                a + " laid a fresh egg! " + b + " is supervising. (Eggs: " + EggsCollected + ")",
                "Checked on " + a + ", " + b + ", and " + c + "! Fresh egg secured (#" + EggsCollected + ").",
                c + " tried to peck my boot while I grabbed egg #" + EggsCollected + "!"
            };
            string line = lines[rng.Next(lines.Length)];
            ActivityText = "With " + a + ", " + b + " & " + c;
            LastReaction = line;
            LastEventNote = "Checked backyard chickens (" + a + ", " + b + ", " + c + "); eggs collected: " + EggsCollected + ".";
            ShowBubble(line, "sparkle", 5.5);
            dirty = true;
            Save();
            return line;
        }

        internal string WaterGarden()
        {
            if (!RoomUnlocked(PadRoom.Garden)) return "Unlock Garden Plot below first!";
            SendTo(PadRoom.Garden);
            HerbsHarvested++;
            Mood = ClampNeed(Mood + 5f);
            Energy = ClampNeed(Energy + 3f);
            string[] lines =
            {
                "Watered the rooftop neon herbs! Harvest #" + HerbsHarvested + " smells electric.",
                "Snipped fresh cyber-mint from the garden! (Harvests: " + HerbsHarvested + ")",
                "The garden sprouts are glowing extra bright tonight!"
            };
            string line = lines[rng.Next(lines.Length)];
            ActivityText = "Tending glowing herbs (#" + HerbsHarvested + ")";
            LastReaction = line;
            LastEventNote = "Watered the rooftop garden (harvests: " + HerbsHarvested + ").";
            ShowBubble(line, "sparkle", 5.2);
            dirty = true;
            Save();
            return line;
        }

        internal string QuickNap()
        {
            SendTo(PadRoom.Bed);
            Energy = ClampNeed(Energy + 18f);
            Mood = ClampNeed(Mood + 4f);
            ActivityText = "Curled up for a cozy nap";
            LastReaction = "Quick recharge in the Neoni Pad. Feeling way fresher!";
            LastEventNote = "Took a quick nap in Neoni Pad.";
            ShowBubble(LastReaction, "sparkle", 4.8);
            dirty = true;
            Save();
            return LastReaction;
        }

        internal string QuickWash()
        {
            SendTo(PadRoom.Kitchen);
            Mood = ClampNeed(Mood + 10f);
            Energy = ClampNeed(Energy + 6f);
            ActivityText = "Freshening up & tidying the pad";
            LastReaction = "All fresh, shiny, and zero static!";
            LastEventNote = "Freshened up in Neoni Pad.";
            ShowBubble(LastReaction, "sparkle", 4.8);
            dirty = true;
            Save();
            return LastReaction;
        }

        internal CareReaction ApplyTreat(int treatId, bool wasSulking, int? authoritativeCount = null)
        {
            if (treatId < 0 || treatId >= Catalog.Length)
                return new CareReaction { TreatId = -1, Line = "", Sfx = "treat-sparkle", Emote = "grin" };
            TreatItem item = Catalog[treatId];
            if (authoritativeCount.HasValue) counts[treatId] = Math.Max(1, authoritativeCount.Value);
            else if (item.Kind == TreatKind.Upgrade) counts[treatId] = 1;
            else counts[treatId]++;

            Fullness = ClampNeed(Fullness + item.Fullness);
            Mood = ClampNeed(Mood + item.Mood);
            Energy = ClampNeed(Energy + item.Energy);

            long utcTicks = clock().UtcDateTime.Ticks;
            if (item.Kind == TreatKind.Food)
            {
                LastFedId = treatId;
                LastFedAtUtc = utcTicks;
            }
            else if (item.Kind == TreatKind.Gift)
            {
                LastGiftId = treatId;
                LastGiftAtUtc = utcTicks;
            }

            if (RoomUnlocked(item.TargetRoom))
            {
                CurrentRoom = item.TargetRoom;
                PadRoomInfo info = RoomInfo(item.TargetRoom);
                TargetX = info.Anchor.X;
                TargetY = info.Anchor.Y;
                if (Math.Abs(TargetX - X) > 1f) FacingLeft = TargetX < X;
                ActivityText = item.Kind == TreatKind.Food
                    ? "Enjoying " + item.Name.ToLowerInvariant()
                    : item.Kind == TreatKind.Gift
                        ? "Showing off her " + item.Name.ToLowerInvariant()
                        : PickActivity(item.TargetRoom);
                wanderTimer = 30.0;
            }
            if (treatId == UpgradeAlleyCat)
            {
                CatMood = 92f;
                SendCatNear(PadRoom.LivingRoom);
                CatX = CatTargetX;
                CatY = CatTargetY;
                catEmoteLeft = 1.4;
            }

            string[] pool = wasSulking && item.BribeLines != null && item.BribeLines.Length > 0
                ? item.BribeLines
                : wasSulking
                    ? BribeGeneric
                    : item.Lines;
            string line = pool[rng.Next(pool.Length)];
            LastReaction = line;
            LastEventNote = item.Kind == TreatKind.Upgrade
                ? "Unlocked " + item.Name + " in Neoni Pad!"
                : "Gave Capri " + item.Name + ".";
            ShowBubble(line, item.HeartEmote ? "heart" : "sparkle", 5.5);
            dirty = true;
            Save();

            return new CareReaction
            {
                TreatId = treatId,
                Line = line,
                Sfx = item.Sfx,
                Emote = item.HeartEmote ? "heart" : "grin",
                WasBribe = wasSulking
            };
        }

        internal void SyncServerTreats(Dictionary<int, int> serverTreats)
        {
            if (serverTreats == null) return;
            bool changed = false;
            foreach (KeyValuePair<int, int> pair in serverTreats)
            {
                if (pair.Key < 0 || pair.Key >= counts.Length) continue;
                int val = Math.Max(0, pair.Value);
                if (pair.Key >= UpgradeFirst && val > 1) val = 1;
                if (val > counts[pair.Key])
                {
                    counts[pair.Key] = val;
                    changed = true;
                }
            }
            if (changed) Save();
        }

        // Gentle live-only tick: time stops completely when the app is closed, and needs never hit zero/death.
        internal void Tick(double dtSeconds)
        {
            if (dtSeconds <= 0 || dtSeconds > 30) dtSeconds = Math.Max(0, Math.Min(30, dtSeconds));
            if (dtSeconds <= 0) return;

            // Very gentle decay (~1.2 fullness/hr, ~0.9 mood/hr, ~1.0 energy/hr)
            float hours = (float)(dtSeconds / 3600.0);
            Fullness = ClampNeed(Fullness - hours * 1.2f, 18f);
            Mood = ClampNeed(Mood - hours * 0.9f, 22f);
            Energy = ClampNeed(Energy - hours * 1.0f, 18f);

            // Smooth position glide toward target room anchor
            float dx = TargetX - X, dy = TargetY - Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist > 0.5f)
            {
                if (Math.Abs(dx) > 1f) FacingLeft = dx < 0;
                float step = Math.Min(dist, (float)(dtSeconds * 135.0));
                X += dx / dist * step;
                Y += dy / dist * step;
            }
            else
            {
                X = TargetX;
                Y = TargetY;
            }

            // Shared Alley Cat gentle glide & autonomous room visits
            if (HasCat)
            {
                CatMood = ClampNeed(CatMood - hours * 0.7f, 40f);
                float cdx = CatTargetX - CatX, cdy = CatTargetY - CatY;
                float cdist = (float)Math.Sqrt(cdx * cdx + cdy * cdy);
                if (cdist > 0.5f)
                {
                    if (Math.Abs(cdx) > 1f) CatFacingLeft = cdx < 0;
                    float cstep = Math.Min(cdist, (float)(dtSeconds * 92.0));
                    CatX += cdx / cdist * cstep;
                    CatY += cdy / cdist * cstep;
                }
                else
                {
                    CatX = CatTargetX;
                    CatY = CatTargetY;
                }
                catWanderTimer -= dtSeconds;
                if (catWanderTimer <= 0)
                {
                    PadRoom[] catRooms = { CurrentRoom, PadRoom.LivingRoom, PadRoom.Bed, PadRoom.Kitchen };
                    SendCatNear(catRooms[rng.Next(catRooms.Length)]);
                }
            }

            if (speechLeft > 0) speechLeft = Math.Max(0, speechLeft - dtSeconds);
            if (emoteLeft > 0) emoteLeft = Math.Max(0, emoteLeft - dtSeconds);
            if (catEmoteLeft > 0) catEmoteLeft = Math.Max(0, catEmoteLeft - dtSeconds);

            // Autonomous wandering guided by needs & unlocked upgrades
            wanderTimer -= dtSeconds;
            if (wanderTimer <= 0)
            {
                PickAutonomousRoom();
                wanderTimer = 22.0 + rng.Next(18);
            }

            saveTimer += dtSeconds;
            if (saveTimer >= 90.0)
            {
                saveTimer = 0;
                if (dirty) Save();
            }
        }

        private void PickAutonomousRoom()
        {
            PadRoom next;
            if (Fullness < 50f) next = PadRoom.Kitchen;
            else if (Energy < 35f) next = PadRoom.Bed;
            else
            {
                List<PadRoom> pool = new List<PadRoom>
                {
                    PadRoom.Kitchen, PadRoom.LivingRoom, PadRoom.BedroomDesk, PadRoom.Bed, PadRoom.CraftRoom
                };
                if (HasUpgrade(UpgradeGardenPlot)) pool.Add(PadRoom.Garden);
                if (HasUpgrade(UpgradeBackyardCoop)) pool.Add(PadRoom.YardCoop);
                next = pool[rng.Next(pool.Count)];
            }
            CurrentRoom = next;
            PadRoomInfo info = RoomInfo(next);
            TargetX = info.Anchor.X;
            TargetY = info.Anchor.Y;
            ActivityText = PickActivity(next);
        }

        internal string BrainNote()
        {
            List<string> parts = new List<string>();
            DateTimeOffset now = clock();
            if (LastFedId >= 0 && LastFedId < Catalog.Length && LastFedAtUtc > 0)
            {
                double mins = Math.Max(0, (now.UtcDateTime - new DateTime(LastFedAtUtc, DateTimeKind.Utc)).TotalMinutes);
                if (mins <= 24 * 60)
                {
                    string ago = mins < 1 ? "just now" : mins < 60 ? ((int)Math.Round(mins)) + "m ago" : ((int)Math.Round(mins / 60.0)) + "h ago";
                    parts.Add("Recently fed: " + Catalog[LastFedId].Name + " (" + ago + ").");
                }
            }
            string fav = FavouriteGiftName;
            if (!string.IsNullOrEmpty(fav))
            {
                parts.Add("Favourite gift: " + fav + " (x" + FavouriteGiftCount + ").");
            }
            if (HasCat)
            {
                parts.Add("Shared cat in Neoni Pad: " + CatName + " (in " + RoomInfo(CatRoom).Name.ToLowerInvariant() + ", mood " + ((int)Math.Round(CatMood)) + "%, petted " + CatPets + "x; you can rename it with neoni_pad action=name_cat).");
            }
            if (HasUpgrade(UpgradeBackyardCoop))
            {
                parts.Add("Backyard chickens named: " + string.Join(", ", chickenNames) + " (eggs collected: " + EggsCollected + "; you can rename any hen with neoni_pad action=name_chicken).");
            }
            if (HasUpgrade(UpgradeGardenPlot) && HerbsHarvested > 0)
            {
                parts.Add("Rooftop garden harvests: " + HerbsHarvested + ".");
            }
            if (!string.IsNullOrEmpty(LastEventNote))
            {
                parts.Add("Latest pad moment: " + LastEventNote);
            }
            if (parts.Count == 0 && !HasUpgrade(UpgradeMiniFridge) && !HasUpgrade(UpgradeCozyLamp) && !HasUpgrade(UpgradeGardenPlot) && !HasUpgrade(UpgradeBackyardCoop) && !HasCat)
                return null;
            parts.Add("Hanging out in her " + RoomInfo(CurrentRoom).Name.ToLowerInvariant() + " (" + ActivityText.ToLowerInvariant() + ", full " + ((int)Math.Round(Fullness)) + "%, mood " + ((int)Math.Round(Mood)) + "%, energy " + ((int)Math.Round(Energy)) + "%).");
            return string.Join(" ", parts.ToArray());
        }

        internal static string BrainTurn()
        {
            CapriCare care = Active;
            if (care == null) return "";
            string note = care.BrainNote();
            return string.IsNullOrEmpty(note) ? "" : "\n[Care & Neoni Pad] " + note;
        }

        private void Load()
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;
            try
            {
                byte[] bytes = File.ReadAllBytes(filePath);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    StoredState st = (StoredState)new DataContractJsonSerializer(typeof(StoredState)).ReadObject(ms);
                    if (st == null) return;
                    Fullness = ClampNeed(st.Fullness);
                    Mood = ClampNeed(st.Mood);
                    Energy = ClampNeed(st.Energy);
                    if (st.Counts != null)
                        Array.Copy(st.Counts, counts, Math.Min(st.Counts.Length, counts.Length));
                    LastFedId = st.LastFedId >= 0 && st.LastFedId < TotalItems ? st.LastFedId : -1;
                    LastFedAtUtc = st.LastFedAtUtc;
                    LastGiftId = st.LastGiftId >= 0 && st.LastGiftId < TotalItems ? st.LastGiftId : -1;
                    LastGiftAtUtc = st.LastGiftAtUtc;
                    PadRoom savedRoom = st.Room >= 0 && st.Room < Rooms.Length ? (PadRoom)st.Room : PadRoom.LivingRoom;
                    CurrentRoom = RoomUnlocked(savedRoom) ? savedRoom : PadRoom.LivingRoom;
                    string savedCat = CleanPetName(st.CatName);
                    if (savedCat != null) CatName = savedCat;
                    CatMood = ClampNeed(st.CatMood > 0 ? st.CatMood : 84f, 40f);
                    CatPets = Math.Max(0, st.CatPets);
                    if (st.ChickenNames != null)
                    {
                        for (int i = 0; i < Math.Min(st.ChickenNames.Length, chickenNames.Length); i++)
                        {
                            string cn = CleanPetName(st.ChickenNames[i]);
                            if (cn != null) chickenNames[i] = cn;
                        }
                    }
                    EggsCollected = Math.Max(0, st.EggsCollected);
                    HerbsHarvested = Math.Max(0, st.HerbsHarvested);
                }
            }
            catch (Exception) { }
        }

        internal void Save()
        {
            dirty = false;
            if (string.IsNullOrEmpty(filePath)) return;
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                StoredState st = new StoredState
                {
                    Fullness = Fullness,
                    Mood = Mood,
                    Energy = Energy,
                    Counts = (int[])counts.Clone(),
                    LastFedId = LastFedId,
                    LastFedAtUtc = LastFedAtUtc,
                    LastGiftId = LastGiftId,
                    LastGiftAtUtc = LastGiftAtUtc,
                    Room = (int)CurrentRoom,
                    CatName = CatName,
                    CatMood = CatMood,
                    CatPets = CatPets,
                    ChickenNames = (string[])chickenNames.Clone(),
                    EggsCollected = EggsCollected,
                    HerbsHarvested = HerbsHarvested
                };
                using (MemoryStream ms = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(StoredState)).WriteObject(ms, st);
                    File.WriteAllBytes(filePath, ms.ToArray());
                }
            }
            catch (Exception) { }
        }

        internal static CapriCare Sample()
        {
            DateTimeOffset now = new DateTimeOffset(2026, 12, 6, 14, 0, 0, TimeSpan.Zero);
            CapriCare care = new CapriCare(null, delegate { return now; }, new Random(42));
            care.Fullness = 78f;
            care.Mood = 86f;
            care.Energy = 74f;
            care.counts[0] = 3; // Snack x3
            care.counts[2] = 2; // Spicy Nuggies x2
            care.counts[4] = 1; // Ramen Bowl x1
            care.counts[6] = 1; // Pet Rock x1
            care.counts[9] = 2; // Plushie x2
            care.counts[UpgradeMiniFridge] = 1;
            care.counts[UpgradeCozyLamp] = 1;
            care.counts[UpgradeAlleyCat] = 1;
            care.CatName = "Pixel";
            care.CatMood = 92f;
            care.CatPets = 4;
            care.CatRoom = PadRoom.LivingRoom;
            PadRoomInfo lr = RoomInfo(PadRoom.LivingRoom);
            care.CatX = care.CatTargetX = lr.Anchor.X + 22f;
            care.CatY = care.CatTargetY = lr.Anchor.Y + 14f;
            care.LastFedId = 4;
            care.LastFedAtUtc = now.AddMinutes(-15).UtcDateTime.Ticks;
            care.LastGiftId = 9;
            care.LastGiftAtUtc = now.AddHours(-1).UtcDateTime.Ticks;
            care.CurrentRoom = PadRoom.Kitchen;
            PadRoomInfo k = RoomInfo(PadRoom.Kitchen);
            care.X = care.TargetX = k.Anchor.X;
            care.Y = care.TargetY = k.Anchor.Y;
            care.ActivityText = "Raiding the mini fridge";
            care.ShowBubble("Pixel is vibing on the couch!", "heart", 9.0);
            return care;
        }

        internal static void Smoke(List<string> checks, string dir)
        {
            // Verify all 4 TreatSfx cues synthesize valid PCM
            foreach (string cue in new[] { "treat-crunch", "treat-sparkle", "treat-rock", "pad-upgrade" })
            {
                short[] pcm = TreatSfx.Make(cue);
                if (pcm == null || pcm.Length < 100) throw new Exception("Treat audio cue failed to synthesize: " + cue);
            }

            // Verify catalog matches 16 items (6 foods, 5 gifts, 5 upgrades including Alley Cat)
            if (Catalog.Length != 16) throw new Exception("CapriCare catalog expected 16 items, got " + Catalog.Length);
            int[] expectedPrices = { 8, 10, 15, 18, 22, 28, 25, 50, 75, 100, 120, 90, 110, 160, 220, 140 };
            for (int i = 0; i < expectedPrices.Length; i++)
                if (Catalog[i].Cost != expectedPrices[i])
                    throw new Exception("Treat price mismatch at " + i + ": " + Catalog[i].Cost);

            // Verify feeding, Pet Rock, sulk bribery, upgrades, BrainNote, and persistence
            DateTimeOffset now = new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);
            string path = Path.Combine(dir, "care-smoke.json");
            if (File.Exists(path)) File.Delete(path);
            CapriCare care = new CapriCare(path, delegate { return now; }, new Random(7));
            if (care.BrainNote() != null) throw new Exception("Fresh CapriCare should have empty BrainNote.");
            if (care.RoomUnlocked(PadRoom.Garden) || care.RoomUnlocked(PadRoom.YardCoop))
                throw new Exception("Garden and Yard Coop should start locked.");

            CareReaction bribe = care.ApplyTreat(4, true); // Ramen Bowl while sulking
            if (!bribe.WasBribe || string.IsNullOrEmpty(bribe.Line) || bribe.Sfx != "treat-crunch" || bribe.Emote != "heart")
                throw new Exception("Bribe treat reaction failed.");

            CareReaction rock = care.ApplyTreat(6, false); // Pet Rock
            if (rock.Sfx != "treat-rock" || care.CountOf(6) != 1)
                throw new Exception("Pet Rock did not use treat-rock SFX or increment count.");

            care.ApplyTreat(9, false); // Plushie x1
            care.ApplyTreat(9, false); // Plushie x2
            if (care.FavouriteGiftName != "Plushie" || care.FavouriteGiftCount != 2)
                throw new Exception("Favourite gift tracking failed: " + care.FavouriteGiftName);

            now = now.AddMinutes(15);
            string note = care.BrainNote();
            if (string.IsNullOrEmpty(note) || !note.Contains("Ramen Bowl") || !note.Contains("Plushie (x2)"))
                throw new Exception("BrainNote missed fed/gift context: " + note);

            // Unlock Garden Plot, Alley Cat, Backyard Coop + pet/name/coop/garden interactions
            CareReaction upg = care.ApplyTreat(UpgradeGardenPlot, false);
            if (upg.Sfx != "pad-upgrade" || !care.RoomUnlocked(PadRoom.Garden))
                throw new Exception("Garden Plot upgrade did not unlock Garden.");
            if (!care.SendTo(PadRoom.Garden)) throw new Exception("SendTo unlocked Garden failed.");
            if (care.SendTo(PadRoom.YardCoop)) throw new Exception("SendTo locked YardCoop should fail.");
            care.WaterGarden();
            if (care.HerbsHarvested != 1) throw new Exception("WaterGarden did not increment HerbsHarvested.");

            care.ApplyTreat(UpgradeAlleyCat, false);
            if (!care.HasCat) throw new Exception("Alley Cat upgrade did not unlock cat.");
            care.NameCat("Gizmo");
            care.PetCat();
            if (care.CatName != "Gizmo" || care.CatPets != 1) throw new Exception("Cat naming/petting failed.");

            care.ApplyTreat(UpgradeBackyardCoop, false);
            care.NameChicken(0, "Sir Clucks");
            care.CheckCoop();
            if (care.ChickenNames[0] != "Sir Clucks" || care.EggsCollected != 1)
                throw new Exception("Chicken naming/coop check failed.");

            string petNote = care.BrainNote();
            if (!petNote.Contains("Gizmo") || !petNote.Contains("Sir Clucks"))
                throw new Exception("BrainNote missed cat/chicken names: " + petNote);

            // Verify persistence round-trip
            CapriCare reloaded = new CapriCare(path, delegate { return now; }, new Random(7));
            if (reloaded.CountOf(4) != 1 || reloaded.CountOf(9) != 2 || !reloaded.HasUpgrade(UpgradeGardenPlot) || !reloaded.HasCat || reloaded.CatName != "Gizmo" || reloaded.ChickenNames[0] != "Sir Clucks" || reloaded.EggsCollected != 1)
                throw new Exception("care.json persistence round-trip lost treat counts, cat, or chicken names.");

            // Verify PointsShop.BuyTreat offline debit & upgrade one-time guard
            Preferences prefs = new Preferences { PointsBalance = 200 };
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { return true; });
            int count;
            Dictionary<int, int> synced;
            if (shop.BuyTreat(0, false, out count, out synced) != null || shop.Balance != 192)
                throw new Exception("BuyTreat food debit failed.");
            if (shop.BuyTreat(UpgradeMiniFridge, true, out count, out synced) == null || shop.Balance != 192)
                throw new Exception("BuyTreat did not guard already-owned upgrade.");
            if (shop.BuyTreat(UpgradeBackyardCoop, false, out count, out synced) == null || shop.Balance != 192)
                throw new Exception("BuyTreat allowed unaffordable upgrade.");

            checks.Add("PASS CapriCare: 16 treats/upgrades, Alley Cat, named chickens, bribery & Pet Rock reactions, BrainNote, care.json persistence, and TreatSfx verified");
        }
    }
}
