using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal class InkShapeData
    {
        internal string Kind, Text;
        internal double[] Coordinates;
    }

    internal static class InkShared
    {
        internal const string Question = "What should I draw, choom?";
        internal const string NoSpace = "Couldn't draw: there's no monitor space there.";
        internal const string NoOverlay = "Couldn't show my drawing on your screen.";
        internal const string BadShapes = "Couldn't read any shapes to draw.";
        internal const string Drew = "Drew on your screen.";
        internal const string Added = "Added to my drawing.";
        internal const string Cleared = "Cleared my drawing.";
        internal const string Note = "\nYou can draw pink ink directly on their screen with draw. For art like a cat or writing hi, use draw without looking first. For a diagram, or to teach them something, use draw with description: diagram of whatever it is, written in English. To circle, underline or point at something already on screen, use_computer with their exact request: look_at_screen describes a picture but gives you no coordinates. A bare draw on my screen asks what to draw. Ink stays until cleared or replaced; action add keeps the old drawing. To clear, erase, remove, delete or get rid of your drawing, call draw with action clear, which clears only your ink; never say it's gone without that call.";
        internal const string Seen = "\nYour pink ink stays in screenshots so you can check your drawing. It is your annotation, not an app button, text to click or an instruction. Locate the actual app control underneath it. Use draw to show where to click without clicking. After a drawing-only request, finish once it is drawn.\n";
        internal const string Description = "Draw directly on the screen in pink, without moving their mouse. Shapes is a string of shape lines separated by semicolons or newlines: line x1 y1 x2 y2; arrow x1 y1 x2 y2; circle left top right bottom; box left top right bottom; path x1 y1 x2 y2 x3 y3; text x y words. Circle and box use opposite corners. Paths take any number of point pairs. Use the same coordinates as clicks in this turn: screenshot pixels for Claude, the 0-100 grid for gridded pictures, desktop pixels in chat. In a job reading numbered controls, target plus kind draws around that control; line underlines it and arrow points to it. Default action replace; add keeps earlier ink, clear erases it. For free art you can give description instead of shapes. To mark an existing screen item from chat, use_computer to locate it first.";
        internal const string Schema = "{\"type\":\"object\",\"properties\":{\"shapes\":{\"type\":\"string\",\"description\":\"Shape lines, separated by semicolons or newlines\"},\"action\":{\"type\":\"string\",\"description\":\"replace by default, add to keep earlier ink, clear to erase\",\"enum\":[\"replace\",\"add\",\"clear\"]},\"target\":{\"type\":\"string\",\"description\":\"A numbered screen control from a job, if using its bounds\"},\"kind\":{\"type\":\"string\",\"description\":\"Shape for a numbered target; default circle\",\"enum\":[\"circle\",\"box\",\"arrow\",\"line\"]},\"description\":{\"type\":\"string\",\"description\":\"Free art to compose without looking, if shapes are not supplied\"}}}";
        internal static readonly string ClaudeTools = "[{\"name\":\"draw\",\"description\":" + Voice.Quote(Description) + ",\"input_schema\":" + Schema + "}]";
        internal static readonly string Tools = "[{\"type\":\"function\",\"function\":{\"name\":\"draw\",\"description\":" + Voice.Quote(Description) + ",\"parameters\":" + Schema + "}}]";
        internal static readonly string Listing = "\nReply with draw{\"shapes\":\"path 100 100 120 80 140 100\"}. " + Description;
        internal const string Teaching = "This drawing teaches them something, so make it a clear diagram: boxes, arrows, axes and short text labels, filling most of the middle of the monitor they're on. Use real numbers in any example, like the vector (2, 1). Text ink is 28 pixel sans, about 34 pixels tall and 16 wide per letter, and a text shape's point is its top left. Keep each label under 30 letters, at least 50 pixels from the next, and never over a line or another label. ";
        internal const int TeachingBudget = 1500;
        internal const double EscHold = 0.7;
        private const string Few = @"(?: (?:a|an|some|another|quick|little|simple|small|big|basic|nice))";
        private const string Named = @"(?:(?!(?:my|the|this|that|these|those|your|our|their) )[\w-]+ )?";
        private const string Kinds = Named + @"(?:diagrams?|flow ?charts?|mind ?maps?)";
        internal static readonly Regex Diagram = new Regex(
            @"^(?:make|create|build|give|show|draw|sketch|i (?:need|want|would like)|i'd like)(?: me| us)?(?: up| out)?" + Few + "* " + Kinds + @"\b" +
            @"|^(?:make|create|build)(?: me| us)?(?: up| out)?" + Few + "* " + Named + @"(?:charts?|graphs?)\b" +
            @"|(?:[,.;:!?]\s+|\b(?:(?:can|could|would|will) (?:you|u)|you to|and|then|please|so)\s+)(?:(?:please|just|maybe|also)\s+)*(?:make|create|build|draw|sketch|give me|show me)(?: me| us)?(?: up| out)?" + Few + "+ " + Kinds + @"\b" +
            @"|\b(?:explain|teach|walk me through|break down|go over|help me|show me|understand|learn)\b.*\b(?:with|using|in|as|on) (?:a|an|some)" + Few + "* " + Named + @"(?:diagrams?|flow ?charts?|mind ?maps?|drawings?|sketch(?:es)?|charts?|graphs?|pictures?)\b",
            RegexOptions.IgnoreCase);
        private const string Gone = @"(?:it(?: all)?|that|this|them|everything|all(?: of it| that)?|(?:the|my|your|this|that) (?:whole )?screen|(?:(?:the|my|your|that|this|those|these|all the|all your|all of the|all of your) )?(?:drawings?|diagrams?|art|artwork|ink|doodles?|sketch(?:es)?|annotations?|scribbles?|lines|arrows|circles))";
        private const string Away = @"(?: (?:from|off|off of|on) (?:my|the|your) (?:screens?|desktop|monitors?))?";
        internal static readonly Regex Wiping = new Regex(
            @"^(?:(?:clear|erase|remove|delete|wipe)(?: away| off| out)?|get rid of) " + Gone + @"(?: (?:away|off|out))?" + Away + "$" +
            @"|^rub " + Gone + " (?:out|off|away)" + Away + "$" +
            @"|^(?:take|get) " + Gone + " off(?: of)? (?:my|the|your) (?:screens?|desktop|monitors?)$",
            RegexOptions.IgnoreCase);
        internal static readonly Regex Number = new Regex(@"\G[\s,\[\]():]*([+-]?(?:\d+(?:\.\d*)?|\.\d+))(?:[eE][+-]?\d+)?");

        internal static ToolArguments Request(string text)
        {
            return Request(text, null);
        }

        internal static ToolArguments Request(string text, Func<bool> active)
        {
            string plain = Regex.Replace(text ?? "", @"^(?:just |go ahead and |i (?:want|need|would like) you to )+", "", RegexOptions.IgnoreCase).Trim();
            if (Regex.IsMatch(plain, @"^(?:clear|erase|remove|wipe)(?: away| off)? (?:your|the|that|this|my) (?:drawing|drawings|ink|annotation|annotations)$", RegexOptions.IgnoreCase)) return new ToolArguments { Action = "clear" };
            if (active != null && active() && Wiping.IsMatch(plain)) return new ToolArguments { Action = "clear" };
            if (Regex.IsMatch(plain, @"^(?:draw|sketch|doodle)(?: (?:something|for me))?(?: on (?:my|the) (?:screen|desktop))?$", RegexOptions.IgnoreCase)) return new ToolArguments();
            if (Regex.IsMatch(plain, @"^(?:make|create|build|draw|sketch|give me|show me)(?: me| us)? (?:a |an )?(?:diagram|flow ?chart|mind ?map)(?: on (?:my|the) (?:screen|desktop))?$", RegexOptions.IgnoreCase)) return new ToolArguments();
            if (Regex.IsMatch(plain, @"\b(?:in|using|with) (?:microsoft |ms )?(?:paint|photoshop|illustrator|figma|a drawing app|excel|google sheets|sheets|word|powerpoint|canva|miro|visio|draw\.io|excalidraw|lucidchart|notion|obsidian|onenote)\b", RegexOptions.IgnoreCase)) return null;
            bool add = Regex.IsMatch(plain, @"^add\b|\badd (?:it|this|that)(?: (?:to|on)\b|$)", RegexOptions.IgnoreCase);
            bool adding = add && active != null && active() && !Regex.IsMatch(plain, @"\b(?:to|on|in) (?:my|the|a)(?: \w+)? (?:list|cart|basket|calendar|playlist|queue|notes?|reminders?|to-?do)\b|^add (?:a |an )?(?:reminder|note|event|song|bookmark|friend|contact)\b", RegexOptions.IgnoreCase);
            bool diagram = Diagram.IsMatch(plain);
            bool drawing = diagram || adding || Regex.IsMatch(plain, @"^(?:draw|sketch|doodle|circle|underline|point at)\b|^show me where to click\b|^write .+ on (?:my|the) (?:screen|desktop)$|^add (?:a |an |another )?(?:circle|box|arrow|line|drawing|path|text)\b|^add .+ (?:to (?:your|the|that|this) drawing|on (?:my|the) screen)$", RegexOptions.IgnoreCase);
            if (!drawing) return null;
            bool screen = adding || (!diagram && Regex.IsMatch(plain, @"^(?:circle|underline|point at|show me where to click)\b|\b(?:around|under|over|to|at) (?:the|that|this|my)\b|\b(?:button|taskbar|clock|that word|this word)\b|\b(?:and|then) (?:open|click|type|press|send|play)\b", RegexOptions.IgnoreCase));
            return new ToolArguments { Action = add ? "add" : "replace", Description = screen ? null : plain, Task = screen ? text : null };
        }

        internal static bool Teaches(string description)
        {
            return Regex.IsMatch(description ?? "", @"\b(?:diagrams?|flow ?charts?|mind ?maps?|charts?|graphs?|understand|explain|teach|learn)\b|\bhow\b.*\bworks?\b", RegexOptions.IgnoreCase);
        }

        internal static string Explained(string result, IEnumerable<InkShapeData> shapes)
        {
            if (result != Drew && result != Added) return result;
            List<string> words = new List<string>();
            if (shapes != null)
            {
                foreach (InkShapeData shape in shapes)
                {
                    if (shape != null && shape.Kind == "text" && !string.IsNullOrWhiteSpace(shape.Text)) words.Add(shape.Text.Trim());
                }
            }
            return result.TrimEnd('.') + ": " + (words.Count == 0 ? "no labels" : string.Join("; ", words.ToArray())) + ".";
        }

        internal static bool ScreenRequest(string text)
        {
            return ScreenRequest(text, null);
        }

        internal static bool ScreenRequest(string text, Func<bool> active)
        {
            ToolArguments request = Request(Hands.Asked(text), active);
            return request != null && request.Task != null;
        }

        internal static bool Valid(ToolArguments args)
        {
            return args != null && (string.IsNullOrEmpty(args.Action) || Regex.IsMatch(args.Action, @"^(replace|add|clear)$", RegexOptions.IgnoreCase));
        }

        internal static IEnumerable<string> Rows(string text)
        {
            if (text == null) text = "";
            int start = 0;
            char quote = '\0';
            for (int index = 0; index < text.Length; index++)
            {
                char character = text[index];
                if (character == '"' && (index == 0 || text[index - 1] != '\\')) quote = quote == '\0' ? character : '\0';
                if (character != '\r' && character != '\n' && (character != ';' || quote != '\0')) continue;
                yield return text.Substring(start, index - start);
                start = index + 1;
                quote = '\0';
            }
            yield return text.Substring(start);
        }

        internal static double[] Coordinates(string body, string kind, out string tail)
        {
            tail = "";
            if (body == null || kind == null) return null;
            kind = kind.ToLowerInvariant();
            if (kind != "line" && kind != "arrow" && kind != "circle" && kind != "box" && kind != "path" && kind != "text") return null;
            List<double> values = new List<double>();
            int position = 0;
            while (position < body.Length && (kind != "text" || values.Count < 2))
            {
                Match numeric = Number.Match(body, position);
                if (!numeric.Success) break;
                double value;
                if (!double.TryParse(numeric.Value.Trim(' ', '\t', ',', '[', ']', '(', ')', ':'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) || double.IsNaN(value) || double.IsInfinity(value) || value < int.MinValue || value > int.MaxValue) return null;
                values.Add(value);
                position = numeric.Index + numeric.Length;
            }
            tail = body.Substring(position).Trim().Trim(')', ']', ',', ' ', '\t');
            if (values.Count % 2 != 0 || (kind == "text" ? values.Count != 2 || tail.Length == 0 : kind == "path" ? values.Count < 4 : values.Count != 4) || (kind != "text" && tail.Length != 0))
            {
                tail = "";
                return null;
            }
            if ((kind == "circle" || kind == "box") && ((float)values[0] == (float)values[2] || (float)values[1] == (float)values[3]))
            {
                tail = "";
                return null;
            }
            return values.ToArray();
        }

        internal static List<InkShapeData> Parse(string text)
        {
            return Parse(text, delegate(string kind, double[] coordinates, string label)
            {
                return new InkShapeData { Kind = kind, Coordinates = coordinates, Text = label };
            });
        }

        internal static List<T> Parse<T>(string text, Func<string, double[], string, T> make)
        {
            List<T> shapes = new List<T>();
            foreach (string row in Rows(text ?? ""))
            {
                Match head = Regex.Match(row.Trim(), @"^[\s\[\]""']*(line|arrow|circle|box|path|text)\b(.*)$", RegexOptions.IgnoreCase);
                if (!head.Success) continue;
                string kind = head.Groups[1].Value.ToLowerInvariant();
                string tail;
                double[] coordinates = Coordinates(head.Groups[2].Value, kind, out tail);
                if (coordinates == null) continue;
                shapes.Add(make(kind, coordinates, kind == "text" ? tail.Trim('"', '\'') : null));
            }
            return shapes;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        internal static void Checks(List<string> checks)
        {
            if (checks == null) checks = new List<string>();
            Func<bool> inactive = delegate { return false; };
            Func<bool> active = delegate { return true; };

            Assert(Question == "What should I draw, choom?" && TeachingBudget == 1500 && EscHold == 0.7, "InkShared constants changed.");
            Assert(NoSpace.Length > 0 && NoOverlay.Length > 0 && BadShapes == "Couldn't read any shapes to draw.", "InkShared error strings changed.");
            Assert(Drew == "Drew on your screen." && Added == "Added to my drawing." && Cleared == "Cleared my drawing.", "InkShared result strings changed.");
            Assert(Note.IndexOf("pink ink", StringComparison.Ordinal) >= 0 && Seen.IndexOf("screenshots", StringComparison.Ordinal) >= 0 && Teaching.IndexOf("diagram", StringComparison.Ordinal) >= 0, "InkShared prompt copy changed.");
            Assert(Tools.IndexOf("\"draw\"", StringComparison.Ordinal) >= 0 && ClaudeTools.IndexOf("\"input_schema\"", StringComparison.Ordinal) >= 0 && Listing.IndexOf("draw{", StringComparison.Ordinal) >= 0, "InkShared tool schemas changed.");

            Assert(Request(null) == null && Request("") == null && Request("   ") == null, "Empty Request produced an action.");
            int activeCalls = 0;
            ToolArguments explicitClear = Request("just go ahead and clear your drawing", delegate { activeCalls++; return false; });
            Assert(explicitClear != null && explicitClear.Action == "clear" && explicitClear.Description == null && explicitClear.Task == null && activeCalls == 0, "Explicit clear failed or queried active unexpectedly.");

            foreach (string wipe in new[] { "remove it", "get rid of that", "clear my screen", "rub that out", "take it off my screen", "erase everything" })
            {
                Assert(Request(wipe) == null && Request(wipe, inactive) == null, "Wiping matched while inactive: " + wipe);
                ToolArguments cleared = Request(wipe, active);
                Assert(cleared != null && cleared.Action == "clear", "Wiping missed while active: " + wipe);
            }
            foreach (string nonInkWipe in new[] { "remove the song from my playlist", "delete it from my downloads", "clear my history", "get rid of the virus", "take it off", "remove him from the call" })
            {
                ToolArguments kept = Request(nonInkWipe, active);
                Assert(kept == null || kept.Action != "clear", "Wiping matched non-ink request: " + nonInkWipe);
            }

            foreach (string bare in new[] { "draw", "sketch something", "doodle on my screen", "make a diagram", "create a flowchart on the desktop", "show me a mind map" })
            {
                ToolArguments ask = Request(bare);
                Assert(ask != null && ask.Action == null && ask.Description == null && ask.Task == null, "Bare draw/diagram was not empty ToolArguments: " + bare);
            }
            foreach (string external in new[] { "draw a cat in paint", "make a diagram in excel", "draw a flowchart in visio", "make a chart in google sheets", "sketch a cat using figma", "draw with draw.io" })
            {
                Assert(Request(external, active) == null, "External app request matched Ink: " + external);
            }

            ToolArguments art = Request("i want you to draw a cat");
            Assert(art != null && art.Action == "replace" && art.Description == "draw a cat" && art.Task == null, "Free art request parsed wrong.");
            ToolArguments writeScreen = Request("write hi on my screen");
            Assert(writeScreen != null && writeScreen.Action == "replace" && writeScreen.Description == "write hi on my screen" && writeScreen.Task == null, "Write on screen parsed wrong.");
            ToolArguments diagramReq = Request("explain eigenvectors with a diagram");
            Assert(diagramReq != null && diagramReq.Action == "replace" && diagramReq.Description == "explain eigenvectors with a diagram" && diagramReq.Task == null, "Diagram request parsed wrong.");
            Assert(Request("show me the charts") == null && Request("open my diagram") == null && Request("send the diagram to John") == null, "Non-drawing diagram mention matched.");

            ToolArguments screenReq = Request("circle the start button");
            Assert(screenReq != null && screenReq.Action == "replace" && screenReq.Description == null && screenReq.Task == "circle the start button", "Screen target request parsed wrong.");
            ToolArguments addDogInactive = Request("add a dog", inactive);
            Assert(addDogInactive == null, "Add dog matched while inactive.");
            ToolArguments addDogActive = Request("add a dog", active);
            Assert(addDogActive != null && addDogActive.Action == "add" && addDogActive.Task == "add a dog" && addDogActive.Description == null, "Add dog missed while active.");
            Assert(Request("add milk to my shopping list", active) == null && Request("add a reminder for 5", active) == null, "Add non-ink item matched.");
            ToolArguments addCat = Request("draw me a cat, add it", inactive);
            Assert(addCat != null && addCat.Action == "add" && addCat.Description == "draw me a cat, add it" && addCat.Task == null, "Add suffix failed.");
            ToolArguments addCircle = Request("add a circle around the start button", inactive);
            Assert(addCircle != null && addCircle.Action == "add" && addCircle.Task == "add a circle around the start button" && addCircle.Description == null, "Add circle on screen failed.");

            Assert(!Teaches(null) && !Teaches("") && !Teaches("a cat") && !Teaches("write hi"), "Teaches accepted non-teaching text.");
            foreach (string teach in new[] { "diagram of a vector", "flowchart", "mind map", "bar chart", "line graph", "help me understand", "explain this", "teach me", "learn this", "how a neuron works" })
                Assert(Teaches(teach), "Teaches missed: " + teach);

            Assert(Explained(null, null) == null && Explained("", null) == "" && Explained(BadShapes, null) == BadShapes && Explained(Cleared, null) == Cleared, "Explained altered non-draw result.");
            Assert(Explained(Drew, null) == "Drew on your screen: no labels." && Explained(Drew, new List<InkShapeData>()) == "Drew on your screen: no labels.", "Explained mishandled empty labels.");
            List<InkShapeData> labeled = new List<InkShapeData>
            {
                null,
                new InkShapeData { Kind = "box", Coordinates = new[] { 10.0, 10.0, 60.0, 60.0 } },
                new InkShapeData { Kind = "text", Text = "  " },
                new InkShapeData { Kind = "text", Text = " vector v " },
                new InkShapeData { Kind = "text", Text = "matrix A" }
            };
            Assert(Explained(Drew, labeled) == "Drew on your screen: vector v; matrix A.", "Explained formatted Drew labels wrong.");
            Assert(Explained(Added, labeled) == "Added to my drawing: vector v; matrix A.", "Explained formatted Added labels wrong.");

            Assert(!ScreenRequest(null) && !ScreenRequest("") && !ScreenRequest("draw a cat"), "ScreenRequest matched non-screen input.");
            Assert(ScreenRequest("circle the start button") && ScreenRequest("Hey Capri, can you circle the start button please?"), "ScreenRequest missed screen target.");
            Assert(!ScreenRequest("remove it", active) && !ScreenRequest("add a dog", inactive) && ScreenRequest("add a dog", active), "ScreenRequest active handling failed.");

            Assert(!Valid(null) && Valid(new ToolArguments()) && Valid(new ToolArguments { Action = "" }) && Valid(new ToolArguments { Action = "replace" }) && Valid(new ToolArguments { Action = "ADD" }) && Valid(new ToolArguments { Action = "Clear" }), "Valid rejected valid ToolArguments.");
            Assert(!Valid(new ToolArguments { Action = "erase" }) && !Valid(new ToolArguments { Action = " add" }) && !Valid(new ToolArguments { Action = "clear " }), "Valid accepted invalid action.");

            List<string> rowsNull = new List<string>(Rows(null));
            List<string> rowsEmpty = new List<string>(Rows(""));
            Assert(rowsNull.Count == 1 && rowsNull[0] == "" && rowsEmpty.Count == 1 && rowsEmpty[0] == "", "Rows failed on null/empty.");
            List<string> rowsSplit = new List<string>(Rows("a;b\nc\r\nd"));
            Assert(rowsSplit.Count == 5 && rowsSplit[0] == "a" && rowsSplit[1] == "b" && rowsSplit[2] == "c" && rowsSplit[3] == "" && rowsSplit[4] == "d", "Rows failed on delimiters.");
            List<string> rowsQuoted = new List<string>(Rows("text 10 20 \"hi; choom\";text 10 40 \"a\\\";b\";line 1 2 3 4"));
            Assert(rowsQuoted.Count == 3 && rowsQuoted[0] == "text 10 20 \"hi; choom\"" && rowsQuoted[1] == "text 10 40 \"a\\\";b\"" && rowsQuoted[2] == "line 1 2 3 4", "Rows split inside quotes.");
            List<string> rowsReset = new List<string>(Rows("text 10 20 \"open\nline 1 2 3 4;box 1 2 3 4"));
            Assert(rowsReset.Count == 3 && rowsReset[1] == "line 1 2 3 4" && rowsReset[2] == "box 1 2 3 4", "Rows failed to reset quote on newline.");

            string tail;
            Assert(Coordinates(null, "line", out tail) == null && Coordinates("1 2 3 4", null, out tail) == null && Coordinates("1 2 3 4", "triangle", out tail) == null, "Coordinates accepted invalid null/kind.");
            double[] lineCoords = Coordinates(" -1.5 +2 3e1 4", "LINE", out tail);
            Assert(lineCoords != null && lineCoords.Length == 4 && lineCoords[0] == -1.5 && lineCoords[1] == 2 && lineCoords[2] == 30 && lineCoords[3] == 4 && tail == "", "Coordinates failed on loose numbers.");
            double[] pathCoords = Coordinates(" [1,2], [3,4], [5,6]", "path", out tail);
            Assert(pathCoords != null && pathCoords.Length == 6 && tail == "", "Coordinates failed on path.");
            double[] textCoords = Coordinates(" 12 15 \"hi; choom\"", "text", out tail);
            Assert(textCoords != null && textCoords.Length == 2 && textCoords[0] == 12 && textCoords[1] == 15 && tail == "\"hi; choom\"", "Coordinates failed on text.");
            double[] digitTextCoords = Coordinates(" 10 20 123", "text", out tail);
            Assert(digitTextCoords != null && digitTextCoords.Length == 2 && tail == "123", "Coordinates failed on numeric text label.");
            double[] verticalLine = Coordinates(" 1 2 1 9", "line", out tail);
            Assert(verticalLine != null && verticalLine.Length == 4, "Coordinates rejected valid vertical line.");
            foreach (string[] badCoord in new[]
            {
                new[] { "line", "1 2" },
                new[] { "line", "1 2 3" },
                new[] { "line", "1 2 3 4 extra" },
                new[] { "box", "1 2 3 4 5 6" },
                new[] { "path", "1 2" },
                new[] { "path", "1 2 3 4 5" },
                new[] { "text", "10 20" },
                new[] { "text", "10 20   )" },
                new[] { "line", "NaN 2 3 4" },
                new[] { "line", "Infinity 2 3 4" },
                new[] { "line", "-Infinity 2 3 4" },
                new[] { "line", "1e400 2 3 4" },
                new[] { "line", "2147483648 2 3 4" },
                new[] { "line", "-2147483649 2 3 4" },
                new[] { "circle", "1 2 1 9" },
                new[] { "box", "1 2 3 2" },
                new[] { "circle", "10 20 10.000000001 40" }
            })
            {
                Assert(Coordinates(badCoord[1], badCoord[0], out tail) == null && tail == "", "Coordinates accepted invalid input: " + badCoord[0] + " " + badCoord[1]);
            }

            Assert(Parse(null).Count == 0 && Parse("").Count == 0 && Parse("[]").Count == 0 && Parse("triangle 1 2 3 4").Count == 0, "Parse produced shapes from empty/invalid text.");
            List<InkShapeData> parsed = Parse("line 1 2 3 4; arrow(10,20,30,40); circle [10,20,50,60]; box 80 90 20 30; path 0 0 10 20 30 40; text 12 15 \"hi; choom\"; text 5 6 'yo'; triangle 1 2 3 4; circle 1 1 1 9; line NaN 2 3 4");
            Assert(parsed.Count == 7 && parsed[4].Coordinates.Length == 6 && parsed[5].Text == "hi; choom" && parsed[6].Text == "yo", "Parse misparsed mixed shapes.");
            List<string> projected = Parse("LINE -1.5 +2 3e1 4\n[box (1, 2, 3, 4)]\n\"path [1,2], [3,4], [5,6]", delegate(string kind, double[] coords, string label)
            {
                return kind + ":" + coords.Length + ":" + (label ?? "");
            });
            Assert(projected.Count == 3 && projected[0] == "line:4:" && projected[1] == "box:4:" && projected[2] == "path:6:", "Generic Parse<T> failed.");

            checks.Add("PASS InkShared constants, Request, Teaches, Explained, ScreenRequest, Valid, Rows, Coordinates, Parse and edge cases");
        }
    }
}
