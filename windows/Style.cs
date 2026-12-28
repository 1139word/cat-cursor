using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;

// Member names match the Mac app's styles.json, so styles can be shared between the two.
enum Animal { cat, fox, bunny, bear, dog, kancil, picture }
enum Pattern { solid, tabby, tuxedo, patches, points, spots, suit, hood }
enum Accessory { none, collar, bow, santa, cape, wizard, crown, glasses, specs, scarf, backpack, wings, fairy, goggles, hearts, monocle, sunhat, ring, surfboard, antlers, rednose, garland, gift }
/// Where something is worn. One thing in each place, so a hat, glasses, a scarf and a cape can be worn together.
enum Slot { head, face, neck, back }

/// Everything that makes one character look different from another. Colours are "RRGGBB".
sealed class Style
{
    public string id = Guid.NewGuid().ToString().ToUpperInvariant(), name = "Midnight";
    public Animal animal = Animal.cat;
    public Pattern pattern = Pattern.solid;
    public string fur = "050505", fur2 = "2A2A2A", eye = "E5B437", pupil = "050505";
    public float pupilSize = 0.68f, eyeSize = 1;
    public string outline = "FAFAF7";
    public float outlineWidth = 1;
    public string inner = "161616";
    public bool nose = false;
    public string accent = "E5B437";
    public Power hero = Power.none;     // called "hero" in the Mac's files too
    public Accessory headWear = Accessory.none, faceWear = Accessory.none, neckWear = Accessory.none, backWear = Accessory.none;
    // accessoryColor is for what is on the back, and for a hero's boots.
    public string headColor = "D8392F", faceColor = "D8392F", neckColor = "D8392F", accessoryColor = "D8392F";
    public bool halo = false, fireTail = false;
    public string haloColor = "FFD23F", fireColor = "FF6A1A";
    public Trail trail = Trail.none;
    public string trailColor = "FFD23F";
    public float chub = 1, head = 1, ears = 1, tail = 1, fluff = 1;
    public string word = "MEOW!", emoji = "\U0001F438", imageFile = null;

    public static string[] AnimalLabels => Enum.GetNames(typeof(Animal)).Select(n => Lang.L("animal." + n)).ToArray();
    public static string[] PatternLabels => Enum.GetNames(typeof(Pattern)).Select(n => Lang.L("pattern." + n)).ToArray();
    public static readonly Accessory[][] Places = {
        new[] { Accessory.none, Accessory.santa, Accessory.wizard, Accessory.crown, Accessory.sunhat, Accessory.antlers },
        new[] { Accessory.none, Accessory.glasses, Accessory.specs, Accessory.goggles, Accessory.hearts, Accessory.monocle, Accessory.rednose },
        new[] { Accessory.none, Accessory.collar, Accessory.bow, Accessory.scarf, Accessory.ring, Accessory.garland },
        new[] { Accessory.none, Accessory.cape, Accessory.backpack, Accessory.wings, Accessory.fairy, Accessory.surfboard, Accessory.gift } };
    public static Slot PlaceOf(Accessory a) => (Slot)Math.Max(0, Array.FindIndex(Places, p => Array.IndexOf(p, a) > 0));
    public Accessory On(Slot p) => p == Slot.head ? headWear : p == Slot.face ? faceWear : p == Slot.neck ? neckWear : backWear;
    public string ColourOf(Slot p) => p == Slot.head ? headColor : p == Slot.face ? faceColor : p == Slot.neck ? neckColor : accessoryColor;
    public void Colour(Slot p, string v) { if (p == Slot.head) headColor = v; else if (p == Slot.face) faceColor = v; else if (p == Slot.neck) neckColor = v; else accessoryColor = v; }
    /// The colour a costume starts with. A colour somebody picked is kept when they try on something else.
    /// The colour a thing comes in.
    public static string Usual(Accessory a) => a == Accessory.antlers ? "9A6A3A" : a == Accessory.rednose ? "E5322D" : a == Accessory.garland ? "2F7D4A" : a == Accessory.gift ? "C8302B" : a == Accessory.wizard ? "5B3FA8" : a == Accessory.sunhat ? "E8C57A" : a == Accessory.ring ? "E8453C" : a == Accessory.surfboard ? "22B3A6" : a == Accessory.crown ? "F3C232" : a == Accessory.glasses ? "2D7BE5" : a == Accessory.specs ? "6B4226" : a == Accessory.scarf ? "2F9E6E" : a == Accessory.backpack ? "3E8EDE" : a == Accessory.wings ? "F4F1FF" : a == Accessory.fairy ? "C4B0FF" : a == Accessory.goggles ? "17A2B8" : a == Accessory.hearts ? "E8467C" : a == Accessory.monocle ? "D9A62E" : "D8392F";
    public void Wear(Accessory a) { if (a != Accessory.none) Wear(PlaceOf(a), a); }
    public void Wear(Slot p, Accessory a)
    {
        if (string.Equals(ColourOf(p), Usual(On(p)), StringComparison.OrdinalIgnoreCase)) Colour(p, Usual(a));
        if (p == Slot.head) headWear = a; else if (p == Slot.face) faceWear = a; else if (p == Slot.neck) neckWear = a; else backWear = a;
    }
    public static string Word(Animal a) => new[] { "MEOW!", "YIP!", "SQUEAK!", "ROAR!", "WOOF!", "CICIT!", "HEY!" }[(int)a];

    public static readonly Style[] Builtins = {
        new Style { id = "midnight" },
        new Style { id = "marmalade", name = "Marmalade", pattern = Pattern.tabby, fur = "F08C2E", fur2 = "B9531A", eye = "FFFFFF", pupil = "1A1210", pupilSize = 0.84f, inner = "F6B07A" },
        new Style { id = "tuxedo", name = "Tuxedo", pattern = Pattern.tuxedo, fur = "17181C", fur2 = "FBFAF6", eye = "8CCB5E", pupil = "0B0B0B", pupilSize = 0.7f, outline = "D9DCE3", inner = "E9A7A7", nose = true, neckWear = Accessory.bow },
        new Style { id = "calico", name = "Calico", pattern = Pattern.patches, fur = "FBF5EA", fur2 = "E58A3A", eye = "5B9E6B", pupil = "171310", pupilSize = 0.74f, outline = "C9BBA6", inner = "F2B6AC", nose = true },
        new Style { id = "siamese", name = "Siamese", pattern = Pattern.points, fur = "EFE2CC", fur2 = "4A382F", eye = "6FB6E8", pupil = "14202B", pupilSize = 0.62f, inner = "6B5145" },
        new Style { id = "smoke", name = "Smoke", pattern = Pattern.tabby, fur = "8E97A3", fur2 = "59626F", eye = "F2D24B", pupil = "15181C", pupilSize = 0.66f, inner = "C8A3A6", nose = true, neckWear = Accessory.collar, chub = 1.1f },
        new Style { id = "fox", name = "Fox", animal = Animal.fox, pattern = Pattern.tuxedo, fur = "E2642B", fur2 = "FFF6EA", eye = "2A1712", pupil = "1A0E0A", pupilSize = 0.9f, eyeSize = 0.85f, inner = "3A2019", nose = true, ears = 1.05f, tail = 1.05f, fluff = 2.6f, word = "YIP!" },
        new Style { id = "bunny", name = "Bunny", animal = Animal.bunny, fur = "FFF9F3", fur2 = "F3DCD3", eye = "3A2B2B", pupil = "241919", pupilSize = 0.9f, outline = "D9C6BF", inner = "F6B8BE", nose = true, accent = "F08CA0", word = "SQUEAK!" },
        new Style { id = "bear", name = "Bear", animal = Animal.bear, fur = "8A5A3A", fur2 = "D9B48C", eye = "20130C", pupil = "160C07", pupilSize = 0.9f, eyeSize = 0.8f, inner = "D9B48C", nose = true, chub = 1.18f, word = "ROAR!" },
        new Style { id = "puppy", name = "Puppy", animal = Animal.dog, pattern = Pattern.patches, fur = "FFF4E2", fur2 = "A86A3D", eye = "2A1B12", pupil = "1B110B", pupilSize = 0.9f, outline = "CDB79C", inner = "A86A3D", nose = true, neckWear = Accessory.collar, neckColor = "3E8EDE", word = "WOOF!" },
        new Style { id = "kancil", name = "Kancil", animal = Animal.kancil, fur = "A8622F", fur2 = "FFF3E0", eye = "1E120C", pupil = "100906", pupilSize = 0.95f, eyeSize = 0.86f, head = 0.87f, inner = "E6A595", nose = true, word = "CICIT!" },
        new Style { id = "santa", name = "Santa Paws", headWear = Accessory.santa },
        new Style { id = "frog", name = "Emoji", animal = Animal.picture, word = "RIBBIT!" },
        // Heroes: fur2 is the suit, accessoryColor the cape and boots, accent the power.
        new Style { id = "voltpaw", name = "Voltpaw", animal = Animal.cat, pattern = Pattern.hood, fur = "FFD9A0", fur2 = "4B2A9B", eye = "FFFFFF", pupil = "1B1036", pupilSize = 0.72f, inner = "FFC83D", nose = true, accent = "27C4F5", backWear = Accessory.cape, accessoryColor = "FFC21F", word = "ZAP!", hero = Power.lightning },
        new Style { id = "emberfox", name = "Emberfox", animal = Animal.fox, pattern = Pattern.suit, fur = "E2642B", fur2 = "2C2A33", eye = "FFFFFF", pupil = "1A0E0A", pupilSize = 0.75f, eyeSize = 0.95f, inner = "3A2019", nose = true, accent = "FF7A1A", backWear = Accessory.cape, accessoryColor = "E8352B", ears = 1.05f, tail = 1.05f, fluff = 2.6f, word = "FWOOSH!", hero = Power.fire },
        new Style { id = "frostbun", name = "Frostbun", animal = Animal.bunny, pattern = Pattern.suit, fur = "FFFFFF", fur2 = "3D8FD1", eye = "FFFFFF", pupil = "123A5E", pupilSize = 0.78f, outline = "D3E6F2", inner = "A9DCF5", nose = true, accent = "5BC4F0", backWear = Accessory.cape, accessoryColor = "BFEAFB", word = "BRRR!", hero = Power.ice },
        new Style { id = "bouldor", name = "Bouldor", animal = Animal.bear, pattern = Pattern.suit, fur = "A8704A", fur2 = "1F8A63", eye = "FFFFFF", pupil = "160C07", pupilSize = 0.75f, eyeSize = 0.9f, inner = "D9B48C", nose = true, accent = "E0A03A", backWear = Accessory.cape, accessoryColor = "E8702A", chub = 1.24f, word = "BOOM!", hero = Power.quake },
        new Style { id = "duskclaw", name = "Duskclaw", animal = Animal.cat, pattern = Pattern.hood, fur = "8D8797", fur2 = "1E1B2B", eye = "7CF0B4", pupil = "10131A", pupilSize = 0.5f, inner = "4A3F6B", accent = "7A4FE0", backWear = Accessory.cape, accessoryColor = "5038B0", word = "POOF!", hero = Power.shadow },
        new Style { id = "novahound", name = "Novahound", animal = Animal.dog, pattern = Pattern.suit, fur = "FFF4E2", fur2 = "0F8B8D", eye = "FFFFFF", pupil = "1B110B", pupilSize = 0.78f, outline = "CDB79C", inner = "A86A3D", nose = true, accent = "FFC933", backWear = Accessory.cape, accessoryColor = "F0569A", word = "TA-DA!", hero = Power.stars },
    };
    /// What people read. A style is saved with its English words, and words somebody typed are never translated.
    public string Title { get { var b = Builtins.FirstOrDefault(x => x.id == id); return b != null && b.name == name ? Lang.L("style." + id) : name; } }
    public string Says => Words.TryGetValue(word ?? "", out var k) ? Lang.L("word." + k) : word;
    static readonly Dictionary<string, string> Words = new Dictionary<string, string> { ["MEOW!"] = "meow", ["YIP!"] = "yip", ["SQUEAK!"] = "squeak", ["ROAR!"] = "roar", ["WOOF!"] = "woof", ["HEY!"] = "hey", ["CICIT!"] = "cicit", ["RIBBIT!"] = "ribbit", ["ZAP!"] = "zap", ["FWOOSH!"] = "fwoosh", ["BRRR!"] = "brrr", ["BOOM!"] = "boom", ["POOF!"] = "poof", ["TA-DA!"] = "tada" };
    public bool IsBuiltin => Builtins.Any(b => b.id == id);
    public Style Copy() => (Style)MemberwiseClone();

    static readonly FieldInfo[] Fields = typeof(Style).GetFields(BindingFlags.Public | BindingFlags.Instance);
    /// Every setting in one string: used to compare styles and to name cached pictures.
    public string Key => string.Join("|", Fields.Select(f => Convert.ToString(f.GetValue(this), System.Globalization.CultureInfo.InvariantCulture)));

    public Dictionary<string, object> ToJson()
    {
        var d = new Dictionary<string, object>();
        foreach (var f in Fields)
        {
            var v = f.GetValue(this);
            if (v == null) continue;
            d[f.Name] = v is Pattern p ? (int)p : v is Enum ? v.ToString() : v;
        }
        // The Mac app knows one thing at a time, and only the first eight.
        var one = new[] { backWear, headWear, neckWear, faceWear }.FirstOrDefault(a => a != Accessory.none && a <= Accessory.glasses);
        d["accessory"] = one.ToString();
        return d;
    }
    public static Style FromJson(IDictionary<string, object> d)
    {
        var s = new Style();
        foreach (var f in Fields)
        {
            if (!d.TryGetValue(f.Name, out var v) || v == null) continue;
            if (f.FieldType.IsEnum) { var e = Enum.Parse(f.FieldType, Convert.ToString(v)); if (Enum.IsDefined(f.FieldType, e)) f.SetValue(s, e); }
            else if (f.FieldType == typeof(float)) { var x = Convert.ToSingle(v); if (!float.IsNaN(x) && !float.IsInfinity(x)) f.SetValue(s, x); }
            else f.SetValue(s, Convert.ChangeType(v, f.FieldType));
        }
        // A style from before there were places, or from the Mac: put its one thing where it belongs, in its colour.
        if (!d.ContainsKey("headWear") && d.TryGetValue("accessory", out var old) && Enum.TryParse(Convert.ToString(old), out Accessory w) && Enum.IsDefined(typeof(Accessory), w) && w != Accessory.none)
        { var p = PlaceOf(w); s.Colour(p, s.accessoryColor); if (p == Slot.head) s.headWear = w; else if (p == Slot.face) s.faceWear = w; else if (p == Slot.neck) s.neckWear = w; else s.backWear = w; }
        return s;
    }

    static readonly Random R = new Random();
    static double In(double a, double b) => a + (b - a) * R.NextDouble();
    static T Pick<T>(params T[] l) => l[R.Next(l.Length)];
    public static Style Surprise()
    {
        var s = new Style { name = Pick(Lang.L("surprise.names").Split(',', '，', '、').Select(x => x.Trim()).Where(x => x != "").DefaultIfEmpty("Biscuit").ToArray()), animal = Pick(Animal.cat, Animal.cat, Animal.cat, Animal.fox, Animal.bunny, Animal.bear, Animal.dog, Animal.kancil) };
        s.word = Word(s.animal); s.pattern = (Pattern)R.Next(6);
        double h = In(0, 1); bool dark = R.Next(2) == 0;
        s.fur = Hsb(h, In(0.15, 0.7), dark ? In(0.1, 0.35) : In(0.75, 1));
        s.fur2 = Hsb(h + In(-0.08, 0.08), In(0.2, 0.7), dark ? In(0.6, 1) : In(0.3, 0.6));
        s.eye = Hsb(h + 0.5, 0.65, 0.95); s.pupil = "101010"; s.pupilSize = (float)In(0.6, 0.85);
        s.inner = Hsb(0.98, 0.3, 0.92); s.nose = R.Next(2) == 0; s.accent = s.eye;
        s.accessoryColor = Hsb(h + 0.35, 0.75, 0.85);
        foreach (Slot p in Enum.GetValues(typeof(Slot))) if (R.Next(3) == 0) { s.Wear(p, Places[(int)p][1 + R.Next(Places[(int)p].Length - 1)]); s.Colour(p, Hsb(h + In(0.2, 0.8), 0.75, 0.85)); }
        s.chub = (float)In(0.88, 1.22); s.head = (float)In(0.9, 1.15); s.ears = (float)In(0.8, 1.25); s.tail = (float)In(0.7, 1.2);
        s.fluff = s.animal == Animal.fox ? 2.4f : (float)In(0.9, 1.9);
        return s;
    }
    static string Hsb(double h, double s, double b)
    {
        h = (h - Math.Floor(h)) * 6;
        double F(double n) { double k = (n + h) % 6; return b - b * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); }
        return Hex((int)Math.Round(F(5) * 255), (int)Math.Round(F(3) * 255), (int)Math.Round(F(1) * 255));
    }
    public static string Hex(int r, int g, int b) => $"{r:X2}{g:X2}{b:X2}";
    public static Color Rgb(string hex, double alpha = 1)
    {
        int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v);
        return Color.FromArgb((int)(Math.Max(0, Math.Min(1, alpha)) * 255), v >> 16 & 255, v >> 8 & 255, v & 255);
    }
    public static V4 Vec(string hex) { var c = Rgb(hex); return new V4(c.R / 255f, c.G / 255f, c.B / 255f, 1); }
}
