using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace QuickSheetUnitConv;

class Program
{
    static void Main(string[] args)
    {
        using var reader = new System.IO.StreamReader(Console.OpenStandardInput());
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var request = JsonSerializer.Deserialize<JsonElement>(line);
                var input = request.GetProperty("input").GetString() ?? "";
                var result = ProcessInput(input.Trim());
                var response = new { output = result };
                Console.WriteLine(JsonSerializer.Serialize(response));
                Console.Out.Flush();
            }
            catch (Exception ex)
            {
                var err = new { output = $"Error: {ex.Message}" };
                Console.WriteLine(JsonSerializer.Serialize(err));
                Console.Out.Flush();
            }
        }
    }

    static string ProcessInput(string input)
    {
        if (string.IsNullOrEmpty(input) || input == "help")
            return GetHelp();

        if (input == "categories" || input == "cats")
            return GetCategories();

        // Parse: "100 km to mi" or "100km mi" or "32 F C" or "categories"
        var parsed = ParseConversion(input);
        if (parsed == null)
            return "Usage: <value> <from_unit> [to] <to_unit> | Example: 100 km to mi";

        var (value, fromUnit, toUnit) = parsed.Value;

        // Special case: temperature
        if (IsTemperatureUnit(fromUnit) && IsTemperatureUnit(toUnit))
            return ConvertTemperature(value, fromUnit, toUnit);

        // Find units in registry
        var fromEntry = FindUnit(fromUnit);
        var toEntry = FindUnit(toUnit);

        if (fromEntry == null)
            return $"Unknown unit: {fromUnit}. Try 'unit: categories' for list.";
        if (toEntry == null)
            return $"Unknown unit: {toUnit}. Try 'unit: categories' for list.";
        if (fromEntry.Value.category != toEntry.Value.category)
            return $"Cannot convert {fromEntry.Value.category} to {toEntry.Value.category}";

        // Convert: value * fromFactor / toFactor
        double result = value * fromEntry.Value.factor / toEntry.Value.factor;
        return $"{FormatNum(value)} {fromEntry.Value.display} = {FormatNum(result)} {toEntry.Value.display}";
    }

    static (double value, string fromUnit, string toUnit)? ParseConversion(string input)
    {
        var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Try: "100 km to mi" or "100 km mi" or "100km to mi"
        if (parts.Length >= 3)
        {
            if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            {
                if (parts.Length == 4 && parts[2].Equals("to", StringComparison.OrdinalIgnoreCase))
                    return (val, parts[1].ToLowerInvariant(), parts[3].ToLowerInvariant());
                if (parts.Length == 3)
                    return (val, parts[1].ToLowerInvariant(), parts[2].ToLowerInvariant());
            }
        }

        // Try: "100km mi" (number glued to unit)
        if (parts.Length >= 2)
        {
            var firstPart = parts[0];
            int unitStart = 0;
            for (int i = 0; i < firstPart.Length; i++)
            {
                if (!char.IsDigit(firstPart[i]) && firstPart[i] != '.' && firstPart[i] != '-')
                {
                    unitStart = i;
                    break;
                }
            }
            if (unitStart > 0)
            {
                var numStr = firstPart[..unitStart];
                var fromU = firstPart[unitStart..];
                var toU = parts.Length == 3 && parts[1].Equals("to", StringComparison.OrdinalIgnoreCase)
                    ? parts[2] : parts[1];
                if (double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double val2))
                    return (val2, fromU.ToLowerInvariant(), toU.ToLowerInvariant());
            }
        }

        return null;
    }

    static bool IsTemperatureUnit(string u) =>
        u is "c" or "celsius" or "f" or "fahrenheit" or "k" or "kelvin" or "°c" or "°f";

    static string ConvertTemperature(double value, string from, string to)
    {
        double celsius = from switch
        {
            "c" or "celsius" or "°c" => value,
            "f" or "fahrenheit" or "°f" => (value - 32) * 5.0 / 9.0,
            "k" or "kelvin" => value - 273.15,
            _ => value
        };

        string fromDisplay = from switch { "c" or "celsius" or "°c" => "°C", "f" or "fahrenheit" or "°f" => "°F", _ => "K" };

        double result = to switch
        {
            "c" or "celsius" or "°c" => celsius,
            "f" or "fahrenheit" or "°f" => celsius * 9.0 / 5.0 + 32,
            "k" or "kelvin" => celsius + 273.15,
            _ => celsius
        };

        string toDisplay = to switch { "c" or "celsius" or "°c" => "°C", "f" or "fahrenheit" or "°f" => "°F", _ => "K" };
        return $"{FormatNum(value)} {fromDisplay} = {FormatNum(result)} {toDisplay}";
    }

    static (string category, double factor, string display)? FindUnit(string unit)
    {
        if (Units.TryGetValue(unit, out var entry))
            return entry;
        // Try plural stripping
        if (unit.EndsWith("s") && Units.TryGetValue(unit[..^1], out entry))
            return entry;
        return null;
    }

    static string FormatNum(double val)
    {
        if (Math.Abs(val) < 0.001 && val != 0)
            return val.ToString("E4", CultureInfo.InvariantCulture);
        if (Math.Abs(val) >= 1_000_000)
            return val.ToString("N2", CultureInfo.InvariantCulture);
        if (val == Math.Floor(val) && Math.Abs(val) < 1_000_000)
            return ((long)val).ToString();
        return val.ToString("G6", CultureInfo.InvariantCulture);
    }

    static string GetHelp() =>
        "Unit converter — usage: <value> <from> [to] <to>\n" +
        "Examples: 100 km to mi | 32 f c | 1024 mb gb | 60 mph kph\n" +
        "Commands: categories (list all), help";

    static string GetCategories() =>
        "Categories: length (m,km,mi,ft,in,yd,cm,mm,nm,μm,ly) | " +
        "weight (kg,g,lb,oz,mg,ton,st) | " +
        "temperature (c,f,k) | " +
        "data (b,kb,mb,gb,tb,pb,kib,mib,gib,tib) | " +
        "speed (mps,kph,mph,knot,mach) | " +
        "time (s,ms,min,hr,day,week,month,year) | " +
        "volume (l,ml,gal,qt,pt,cup,floz,tbsp,tsp) | " +
        "area (m2,km2,ft2,acre,hectare,mi2) | " +
        "pressure (pa,kpa,bar,atm,psi,mmhg)";

    static readonly Dictionary<string, (string category, double factor, string display)> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        // Length (base: meter)
        ["m"] = ("length", 1, "m"),
        ["meter"] = ("length", 1, "m"),
        ["km"] = ("length", 1000, "km"),
        ["kilometer"] = ("length", 1000, "km"),
        ["cm"] = ("length", 0.01, "cm"),
        ["centimeter"] = ("length", 0.01, "cm"),
        ["mm"] = ("length", 0.001, "mm"),
        ["millimeter"] = ("length", 0.001, "mm"),
        ["μm"] = ("length", 0.000001, "μm"),
        ["um"] = ("length", 0.000001, "μm"),
        ["micrometer"] = ("length", 0.000001, "μm"),
        ["nm"] = ("length", 0.000000001, "nm"),
        ["nanometer"] = ("length", 0.000000001, "nm"),
        ["mi"] = ("length", 1609.344, "mi"),
        ["mile"] = ("length", 1609.344, "mi"),
        ["ft"] = ("length", 0.3048, "ft"),
        ["foot"] = ("length", 0.3048, "ft"),
        ["feet"] = ("length", 0.3048, "ft"),
        ["in"] = ("length", 0.0254, "in"),
        ["inch"] = ("length", 0.0254, "in"),
        ["yd"] = ("length", 0.9144, "yd"),
        ["yard"] = ("length", 0.9144, "yd"),
        ["ly"] = ("length", 9.461e15, "ly"),
        ["lightyear"] = ("length", 9.461e15, "ly"),

        // Weight (base: kilogram)
        ["kg"] = ("weight", 1, "kg"),
        ["kilogram"] = ("weight", 1, "kg"),
        ["g"] = ("weight", 0.001, "g"),
        ["gram"] = ("weight", 0.001, "g"),
        ["mg"] = ("weight", 0.000001, "mg"),
        ["milligram"] = ("weight", 0.000001, "mg"),
        ["lb"] = ("weight", 0.453592, "lb"),
        ["pound"] = ("weight", 0.453592, "lb"),
        ["oz"] = ("weight", 0.0283495, "oz"),
        ["ounce"] = ("weight", 0.0283495, "oz"),
        ["ton"] = ("weight", 1000, "t"),
        ["tonne"] = ("weight", 1000, "t"),
        ["st"] = ("weight", 6.35029, "st"),
        ["stone"] = ("weight", 6.35029, "st"),

        // Data (base: byte)
        ["b"] = ("data", 1, "B"),
        ["byte"] = ("data", 1, "B"),
        ["kb"] = ("data", 1000, "KB"),
        ["kilobyte"] = ("data", 1000, "KB"),
        ["mb"] = ("data", 1_000_000, "MB"),
        ["megabyte"] = ("data", 1_000_000, "MB"),
        ["gb"] = ("data", 1_000_000_000, "GB"),
        ["gigabyte"] = ("data", 1_000_000_000, "GB"),
        ["tb"] = ("data", 1_000_000_000_000, "TB"),
        ["terabyte"] = ("data", 1_000_000_000_000, "TB"),
        ["pb"] = ("data", 1_000_000_000_000_000, "PB"),
        ["petabyte"] = ("data", 1_000_000_000_000_000, "PB"),
        ["kib"] = ("data", 1024, "KiB"),
        ["mib"] = ("data", 1_048_576, "MiB"),
        ["gib"] = ("data", 1_073_741_824, "GiB"),
        ["tib"] = ("data", 1_099_511_627_776, "TiB"),
        ["bit"] = ("data", 0.125, "bit"),
        ["kbit"] = ("data", 125, "kbit"),
        ["mbit"] = ("data", 125_000, "Mbit"),
        ["gbit"] = ("data", 125_000_000, "Gbit"),

        // Speed (base: m/s)
        ["mps"] = ("speed", 1, "m/s"),
        ["kph"] = ("speed", 0.277778, "km/h"),
        ["kmh"] = ("speed", 0.277778, "km/h"),
        ["mph"] = ("speed", 0.44704, "mph"),
        ["knot"] = ("speed", 0.514444, "knot"),
        ["knots"] = ("speed", 0.514444, "knot"),
        ["mach"] = ("speed", 343, "Mach"),

        // Time (base: second)
        ["s"] = ("time", 1, "s"),
        ["sec"] = ("time", 1, "s"),
        ["second"] = ("time", 1, "s"),
        ["ms"] = ("time", 0.001, "ms"),
        ["millisecond"] = ("time", 0.001, "ms"),
        ["us"] = ("time", 0.000001, "μs"),
        ["μs"] = ("time", 0.000001, "μs"),
        ["microsecond"] = ("time", 0.000001, "μs"),
        ["ns"] = ("time", 0.000000001, "ns"),
        ["nanosecond"] = ("time", 0.000000001, "ns"),
        ["min"] = ("time", 60, "min"),
        ["minute"] = ("time", 60, "min"),
        ["hr"] = ("time", 3600, "hr"),
        ["hour"] = ("time", 3600, "hr"),
        ["day"] = ("time", 86400, "day"),
        ["week"] = ("time", 604800, "week"),
        ["month"] = ("time", 2_592_000, "month"),
        ["year"] = ("time", 31_536_000, "year"),
        ["yr"] = ("time", 31_536_000, "year"),

        // Volume (base: liter)
        ["l"] = ("volume", 1, "L"),
        ["liter"] = ("volume", 1, "L"),
        ["litre"] = ("volume", 1, "L"),
        ["ml"] = ("volume", 0.001, "mL"),
        ["milliliter"] = ("volume", 0.001, "mL"),
        ["gal"] = ("volume", 3.78541, "gal"),
        ["gallon"] = ("volume", 3.78541, "gal"),
        ["qt"] = ("volume", 0.946353, "qt"),
        ["quart"] = ("volume", 0.946353, "qt"),
        ["pt"] = ("volume", 0.473176, "pt"),
        ["pint"] = ("volume", 0.473176, "pt"),
        ["cup"] = ("volume", 0.236588, "cup"),
        ["floz"] = ("volume", 0.0295735, "fl oz"),
        ["tbsp"] = ("volume", 0.0147868, "tbsp"),
        ["tsp"] = ("volume", 0.00492892, "tsp"),

        // Area (base: m²)
        ["m2"] = ("area", 1, "m²"),
        ["sqm"] = ("area", 1, "m²"),
        ["km2"] = ("area", 1_000_000, "km²"),
        ["sqkm"] = ("area", 1_000_000, "km²"),
        ["ft2"] = ("area", 0.092903, "ft²"),
        ["sqft"] = ("area", 0.092903, "ft²"),
        ["acre"] = ("area", 4046.86, "acre"),
        ["hectare"] = ("area", 10_000, "ha"),
        ["ha"] = ("area", 10_000, "ha"),
        ["mi2"] = ("area", 2_590_000, "mi²"),
        ["sqmi"] = ("area", 2_590_000, "mi²"),

        // Pressure (base: pascal)
        ["pa"] = ("pressure", 1, "Pa"),
        ["pascal"] = ("pressure", 1, "Pa"),
        ["kpa"] = ("pressure", 1000, "kPa"),
        ["bar"] = ("pressure", 100_000, "bar"),
        ["atm"] = ("pressure", 101_325, "atm"),
        ["psi"] = ("pressure", 6894.76, "psi"),
        ["mmhg"] = ("pressure", 133.322, "mmHg"),
        ["torr"] = ("pressure", 133.322, "Torr"),
    };
}
