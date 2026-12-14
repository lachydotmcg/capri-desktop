using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class WebsiteAlerts
    {
        private const string QuoteBase = "https://finnhub.io/api/v1/quote?symbol=";
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        internal static WebsiteCheck Stock(string name, string ticker, string key, string minimum, string condition)
        {
            string symbol = (ticker ?? "").Trim().ToUpperInvariant();
            if (!Regex.IsMatch(symbol, @"\A[A-Z]{1,5}([.-][A-Z])?\z")) throw new WebsiteProblem("Enter a US ticker, for example MSFT.");
            decimal percent = 0;
            string value = (minimum ?? "").Trim().TrimEnd('%').Trim();
            if (value.Length > 0 && ((!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out percent)
                && !decimal.TryParse(value, NumberStyles.AllowDecimalPoint, Invariant, out percent)) || percent < 0 || percent >= 100))
                throw new WebsiteProblem("Enter a drop from 0 to under 100%. Leave blank for any fall.");
            return new WebsiteCheck { Name = name, Url = QuoteBase + symbol, Symbol = symbol, QuoteKey = (key ?? "").Trim(),
                MinimumDrop = percent, Condition = Rule(condition) };
        }

        internal static void UseKey(WebsiteCheck watch, WebsiteCheck old)
        {
            if (watch.QuoteKey.Length == 0 && old != null && old.Stock) watch.QuoteKey = old.QuoteKey;
            if (!Regex.IsMatch(watch.QuoteKey ?? "", @"\A[A-Za-z0-9._-]{8,128}\z"))
                throw new WebsiteProblem("Paste your Finnhub API key to read US stock quotes.");
        }

        internal static bool ValidStock(WebsiteCheck row)
        {
            if (row.Topic || row.Hours != 0 || row.Focus != "" || row.Url != QuoteBase + row.Symbol) return false;
            WebsiteCheck clean = Stock("", row.Symbol, row.QuoteKey, row.MinimumDrop.ToString(Invariant), row.Condition);
            UseKey(clean, null);
            return clean.Symbol == row.Symbol && clean.QuoteKey == row.QuoteKey && row.Price >= 0 && row.Price <= 100000000 && row.QuoteTime >= 0
                && row.ConsecutiveDrops >= 0 && row.ConsecutiveDrops < int.MaxValue;
        }

        private static string ReadQuote(Uri endpoint, string key, CancellationToken stop)
        {
            // Fixed destination, no redirects, cookies, query-string secrets or provider error bodies.
            HttpWebRequest request = NetGate.Open(endpoint);
            request.Timeout = request.ReadWriteTimeout = 12000;
            request.Accept = "application/json";
            request.Headers["X-Finnhub-Token"] = key;
            try
            {
                using (CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(stop))
                using (deadline.Token.Register(request.Abort))
                {
                    deadline.CancelAfter(15000);
                    stop.ThrowIfCancellationRequested();
                    using (HttpWebResponse response = NetGate.Response(request, null, false))
                    {
                        if (response.StatusCode != HttpStatusCode.OK) throw new WebsiteProblem("Finnhub did not return a quote.");
                        using (Stream input = response.GetResponseStream())
                        {
                            byte[] bytes = new byte[4097];
                            int total = 0, count;
                            while (total < bytes.Length && (count = input.Read(bytes, total, bytes.Length - total)) > 0) total += count;
                            if (total == bytes.Length) throw new WebsiteProblem("Unexpected quote response.");
                            return Encoding.UTF8.GetString(bytes, 0, total);
                        }
                    }
                }
            }
            catch (WebException error)
            {
                HttpWebResponse response = error.Response as HttpWebResponse;
                int status = response == null ? 0 : (int)response.StatusCode;
                if (response != null) response.Close();
                stop.ThrowIfCancellationRequested();
                throw new WebsiteProblem(status == 401 || status == 403 ? "Check your Finnhub key and quote access."
                    : status == 429 ? "Finnhub rate limit. Retrying next interval." : "Couldn't get a Finnhub quote.");
            }
        }

        private static string Dollars(decimal price) { return "$" + price.ToString("0.00######", Invariant); }
        private static string Reading(decimal price, long time)
        {
            return Dollars(price) + " · " + Epoch.AddSeconds(time).ToString("dd MMM HH:mm:ss 'UTC'", Invariant);
        }

        // A model can misunderstand a numerical condition even with the facts
        // in context. An explicit streak is also a hard minimum on real quotes.
        private static int RequiredDrops(string condition)
        {
            Match count = Regex.Match(condition ?? "",
                @"(?ix)\b(?:(?<n>\d{1,4}|two|three|four|five|six|seven|eight|nine|ten)\s+(?:(?:consecutive|successive|straight)\s+(?:falls|drops|dips|declines|decreases|down\s+(?:ticks|moves|readings))|(?:falls|drops|dips|declines|decreases)\s+in\s+a\s+row)|(?:falls?|drops?|dips?|declines?|decreases?)\s+(?:(?<n>twice)|(?<n>\d{1,4}|two|three|four|five|six|seven|eight|nine|ten)\s+times)\s+(?:in\s+a\s+row|consecutively))\b",
                RegexOptions.CultureInvariant);
            if (!count.Success) return 1;
            string value = count.Groups["n"].Value.ToLowerInvariant();
            int number;
            if (int.TryParse(value, out number)) return Math.Max(1, number);
            if (value == "twice") return 2;
            return Array.IndexOf(new[] { "", "", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" }, value);
        }

        private bool CheckStock(WebsiteCheck watch, Action<Uri> allow, Func<DateTime> now, bool preview, CancellationToken stop, out string read)
        {
            if (!ValidStock(watch)) throw new WebsiteProblem("Check your ticker and Finnhub key.");
            Uri endpoint = new Uri(QuoteBase + watch.Symbol);
            allow(endpoint);
            RemoteJson.Map data = RemoteJson.ParseMap(quote(endpoint, watch.QuoteKey, stop));
            allow(endpoint);
            double number, time;
            if (data == null || !data.Number("c", out number) || !(number >= 0.00000001 && number <= 100000000)
                || !data.Number("t", out time) || !(time >= 1 && time < 100000000000) || time != Math.Floor(time))
                throw new WebsiteProblem("No usable US quote. Check the ticker.");
            decimal price = (decimal)number;
            long stamp = (long)time;
            double age = (now() - Epoch).TotalSeconds - stamp;
            if (age < -60 || age > 20 * 60 || stamp < watch.QuoteTime)
                throw new WebsiteProblem("No fresh quote. The market may be closed.");
            string sample = Reading(price, stamp);
            read = watch.Symbol + " · Finnhub\n" + sample;
            if (preview) return false;
            if (stamp == watch.QuoteTime) { watch.Result = "Waiting for a newer quote"; return false; }

            // Never compare across a long gap (suspend, overnight, unavailable quotes).
            bool first = watch.Price <= 0 || watch.QuoteTime == 0 || stamp - watch.QuoteTime > 35 * 60;
            decimal fall = first ? 0 : (watch.Price - price) * 100 / watch.Price;
            int drops = fall > 0 ? Math.Min(1000000, watch.ConsecutiveDrops + 1) : 0;
            bool signal = false;
            if (first || price > watch.Price) watch.Matched = false;
            watch.Result = first ? "First fresh quote saved" : watch.Matched ? "Already alerted · waiting for a rise" : "Waiting for a drop";
            if (!watch.Matched && fall > 0 && fall >= watch.MinimumDrop)
            {
                string history = (watch.PreviousPrice > 0 ? Dollars(watch.PreviousPrice) + " then " : "") + Dollars(watch.Price) + " then " + Dollars(price);
                bool turn = watch.PreviousPrice > 0 && watch.PreviousPrice < watch.Price;
                string answer = Ask("Check the user's condition against the verified facts below. Use the supplied consecutive drop count, not the number of prices. "
                    + "Only the last transition is new. Reply MATCH if satisfied or if no extra condition was given, WAIT if not yet met, UNKNOWN if the facts are insufficient. "
                    + "For example, one drop is not two consecutive drops. Return one word only. Never give advice.",
                    "Condition: " + (string.IsNullOrEmpty(watch.Condition) ? "(none)" : watch.Condition)
                    + "\nUS ticker: " + watch.Symbol + "\nRecent prices, oldest first: " + history
                    + "\nLatest drop (%): " + fall.ToString("0.######", Invariant)
                    + "\nImmediately after a rise: " + (turn ? "yes" : "no")
                    + "\nVerified consecutive drops: " + drops.ToString(Invariant), stop).ToUpperInvariant();
                if ((now() - Epoch).TotalSeconds - stamp > 20 * 60) throw new WebsiteProblem("The quote expired during review.");
                if (answer != "MATCH" && answer != "WAIT") throw new WebsiteProblem(Unclear);
                if (answer == "WAIT" || drops < RequiredDrops(watch.Condition))
                    watch.Result = "Drop outside your condition";
                else
                {
                    string description = turn ? "Down after a rise" : drops == 2 ? "Second consecutive drop"
                        : drops > 2 ? "Drop " + drops.ToString(Invariant) + " in a row" : "Price fell";
                    string amount = fall < 0.01m ? "under 0.01%" : fall.ToString("0.##", Invariant) + "%";
                    watch.Before = Reading(watch.Price, watch.QuoteTime);
                    watch.After = sample + " · " + description + " by " + amount;
                    watch.Result = watch.Symbol + " down " + amount;
                    watch.Source = "Finnhub · " + watch.Symbol;
                    watch.Matched = signal = true;
                }
            }
            watch.ConsecutiveDrops = drops;
            watch.PreviousPrice = first ? 0 : watch.Price;
            watch.Price = price;
            watch.QuoteTime = stamp;
            watch.Evidence = sample;
            return signal;
        }
    }
}
