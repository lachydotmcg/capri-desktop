using System;
using System.Collections.Generic;
#if CROSS
using Preferences = CapriDesktop.Settings;
#endif

namespace CapriDesktop
{
    internal sealed class PointsRandom : Random
    {
        private readonly int[] sides;
        internal int Picks;

        internal PointsRandom(params int[] sides) { this.sides = sides; }

        public override int Next(int max)
        {
            if (max != 2) throw new Exception("A coin needs two sides.");
            return sides[Picks++ % sides.Length];
        }
    }

    internal static class PointsChecks
    {
        internal static void Missions(List<string> checks)
        {
            DateTimeOffset now = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.FromHours(11));
            long ms = 0;
            int saves = 0;
            Preferences prefs = new Preferences();
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { saves++; return true; });
            Action<int, long, bool> pulse = delegate(int gap, long idle, bool awake)
            {
                now = now.AddMilliseconds(gap);
                ms += gap;
                shop.Pulse(ms, idle, awake);
            };
            pulse(0, 300000, true);
            pulse(5000, 305000, true);
            if (shop.Status(PointsShop.Company, now) != "Paused while you're away") throw new Exception("Away company time did not say it was paused.");
            pulse(1000, 0, false);
            pulse(5000, 0, false);
            if (shop.Status(PointsShop.Company, now) != "Paused while she's asleep or hidden") throw new Exception("Sleep or Hide did not pause company time.");
            pulse(1000, 0, true);
            pulse(5001, 0, true);
            pulse(1000, -1, true);
            pulse(1000, 0, true);
            shop.BreakCompany();
            pulse(1000, 0, true);
            if (shop.Progress(PointsShop.Company) != 0 || saves != 0) throw new Exception("Away, asleep, hidden or a long gap earned company time.");
            for (int i = 0; i < 11; i++) pulse(5000, 0, true);
            if (saves != 0 || shop.Progress(PointsShop.Company) != 55000) throw new Exception("Company progress did not count toward its minute save.");
            pulse(5000, 0, true);
            if (saves != 1 || shop.Progress(PointsShop.Company) != 60000) throw new Exception("A minute of company did not save.");
            for (int hour = 1; hour <= 9; hour++)
            {
                for (int i = hour == 1 ? 12 : 0; i < 720; i++) pulse(5000, 0, true);
                if (shop.Balance != Math.Min(hour, 8) * 5 || shop.Today(PointsShop.Company, now) != Math.Min(hour, 8))
                    throw new Exception("Company paid the wrong amount or went past eight hours.");
            }
            if (shop.Status(PointsShop.Company, now) != "Done for today, back at midnight" || shop.Progress(PointsShop.Company) != 0)
                throw new Exception("Company kept progress past the daily limit.");
            checks.Add("PASS Points company counts active time, skips long gaps, saves each minute and stops at eight hours");

            for (int i = 1; i <= 60; i++)
            {
                if (!shop.Reply() || shop.Balance != 40 + i / 10 * 5 || shop.Today(PointsShop.Chat, now) != i / 10 || shop.Progress(PointsShop.Chat) != i % 10)
                    throw new Exception("Chat did not earn five per ten finished replies.");
            }
            if (shop.Reply() || shop.Balance != 70) throw new Exception("Chat went past six payouts.");
            for (int i = 1; i <= 15; i++)
            {
                if (!shop.Pat() || shop.Balance != 70 + i / 5 * 3 || shop.Today(PointsShop.Pats, now) != i / 5)
                    throw new Exception("Pats did not earn three per five accepted pats.");
                now = now.AddSeconds(9);
                if (i < 15 && (shop.Status(PointsShop.Pats, now) != "Cooldown 0:21" || shop.Pat() || shop.Progress(PointsShop.Pats) != i % 5))
                    throw new Exception("A pat counted before thirty seconds passed.");
                now = now.AddSeconds(21);
            }
            shop.Pat();
            if (shop.Balance != 79 || shop.Today(PointsShop.Pats, now) != 3) throw new Exception("Pats went past three payouts.");
            checks.Add("PASS Points chat and pats pay their set rates, enforce the pat cooldown and stop at their daily limits");

            int saved = saves;
            if (shop.Board(0) || !shop.Board(1) || shop.Balance != 86 || saves != saved + 1)
                throw new Exception("An unfinished board paid or a win did not save both awards together.");
            for (int i = 2; i <= 5; i++)
                if (!shop.Board(i % 2 == 0 ? 2 : 3) || shop.Balance != 86 + (i - 1) * 4 || shop.Today(PointsShop.Finish, now) != i)
                    throw new Exception("Finished losses and draws did not each pay four points.");
            if (shop.Board(3) || shop.Balance != 102) throw new Exception("Board finishes went past five payouts.");
            for (int i = 2; i <= 5; i++)
                if (!shop.Board(1) || shop.Balance != 102 + (i - 1) * 3 || shop.Today(PointsShop.Win, now) != i)
                    throw new Exception("Wins did not each pay three points independently of the finish cap.");
            shop.Board(1);
            if (shop.Balance != 114 || shop.Today(PointsShop.Win, now) != 5) throw new Exception("Wins went past five payouts.");
            for (int i = 1; i <= 4; i++)
                if (!shop.Job() || shop.Balance != 114 + i * 6 || shop.Today(PointsShop.Computer, now) != i)
                    throw new Exception("Her Computer did not pay six points per finished job.");
            if (shop.Job() || shop.Balance != 138 || prefs.PointsLifetime != 138) throw new Exception("Her Computer went past four jobs or the day did not add up to 138 points.");

            checks.Add("PASS Points board finishes, wins and jobs pay their set rates and honor each cap");

            now = new DateTimeOffset(now.Date, now.Offset).AddDays(1).AddSeconds(-2);
            shop.BreakCompany();
            pulse(0, 0, true);
            pulse(5000, 0, true);
            for (int i = 0; i < PointsShop.Missions.Length; i++)
                if (shop.Today(i, now) != 0) throw new Exception("A mission's count did not reset at local midnight.");
            if (shop.Progress(PointsShop.Company) != 3000 || shop.Balance != 138) throw new Exception("Company credited the capped part of its midnight interval or lost the new day.");
            now = new DateTimeOffset(now.Date, now.Offset).AddDays(1).AddSeconds(-9);
            for (int i = 0; i < 9; i++) shop.Reply();
            if (!shop.Pat()) throw new Exception("A new day did not accept a pat.");
            now = now.AddSeconds(9);
            if (shop.Pat() || shop.Progress(PointsShop.Pats) != 1 || shop.Status(PointsShop.Pats, now) != "Cooldown 0:21")
                throw new Exception("Midnight dropped an unfinished pat mission or reset its cooldown.");
            if (!shop.Reply() || shop.Today(PointsShop.Chat, now) != 1 || shop.Balance != 143)
                throw new Exception("The first reply after midnight did not finish the carried chat progress.");
            now = now.AddSeconds(21);
            if (!shop.Pat() || shop.Progress(PointsShop.Pats) != 2) throw new Exception("A pat still could not count after its cooldown.");

            now = new DateTimeOffset(now.Date, now.Offset).AddDays(1).AddSeconds(-1);
            shop.BreakCompany();
            pulse(0, 0, true);
            prefs.PointsProgress[PointsShop.Company] = 3599000;
            pulse(2000, 0, true);
            if (shop.Balance != 148 || shop.Today(PointsShop.Company, now) != 0 || shop.Progress(PointsShop.Company) != 1000)
                throw new Exception("Company charged the last second before midnight to the new day's count.");
            checks.Add("PASS Points reset daily counts at local midnight and keep partial progress and cooldowns");
        }

        internal static void Double(List<string> checks)
        {
            DateTimeOffset now = new DateTimeOffset(2026, 12, 5, 23, 59, 0, TimeSpan.FromHours(11));
            Preferences prefs = new Preferences { PointsBalance = 85 };
            PointsRandom coin = new PointsRandom(1, 0);
            List<PointsPay> pays = new List<PointsPay>();
            bool save = true;
            PointsShop shop = new PointsShop(prefs, delegate { return now; }, delegate { return save; }, null, pays.Add, coin);
            if (shop.Double || shop.FlipsLeft(now) != 10 || !shop.SetDouble(true)) throw new Exception("Double or Nothing did not start off with 10 flips.");
            for (int i = 1; i <= 5; i++)
            {
                int before = shop.Balance;
                if (!shop.Board(1) || pays.Count != 2 * i || pays[2 * i - 2].Flip != 2 || pays[2 * i - 2].Gain != 8 ||
                    pays[2 * i - 1].Flip != 0 || pays[2 * i - 1].Gain != 0 || shop.Balance != before + 8 ||
                    shop.FlipsLeft(now) != 10 - 2 * i || shop.Today(PointsShop.Finish, now) != i || shop.Today(PointsShop.Win, now) != i)
                    throw new Exception("The two board payouts did not flip once each and keep their normal daily counts.");
            }
            if (!shop.Job() || shop.Balance != 131 || shop.TodayTotal(now) != 46 || coin.Picks != 10 ||
                pays[10].Flip != -1 || pays[10].Gain != 6 || shop.FlipsLeft(now) != 0)
                throw new Exception("The payout after the tenth flip did not pay normally.");
            now = now.AddMinutes(1);
            if (shop.FlipsLeft(now) != 10 || shop.TodayTotal(now) != 0 || shop.Today(PointsShop.Finish, now) != 0)
                throw new Exception("Flip allowance, points earned or mission counts crossed midnight.");
            save = false;
            if (shop.Job() || shop.Balance != 131 || shop.FlipsLeft(now) != 10 || pays.Count != 11 || shop.Today(PointsShop.Computer, now) != 0)
                throw new Exception("A failed flip save still changed points, counts or messages.");
            save = true;
            if (!shop.Job() || pays[11].Flip != 0 || shop.Balance != 131 || shop.FlipsLeft(now) != 9)
                throw new Exception("A loss took points from the balance.");
            if (!shop.SetDouble(false) || !shop.Job() || pays[12].Flip != -1 || shop.Balance != 137 || shop.FlipsLeft(now) != 9)
                throw new Exception("Turning the switch off still used a flip.");
            checks.Add("PASS Points flip only the new payout, use ten flips per day and leave the mission limits alone");
        }
    }
}
