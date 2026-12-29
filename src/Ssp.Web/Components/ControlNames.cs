using Ssp.Web.Library;

namespace Ssp.Web.Components;

/// <summary>Read optional control names from SPICE comments. Part numbers still identify the controls.</summary>
internal static class ControlNames
{
    public static Dictionary<string, string> Read(string netlist)
    {
        const string prefix = "* control:";
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var controls = CircuitLibrary.KnobNames(netlist);
        for (var i = 0; i < controls.Count; i++)
        {
            names[$"RV{i + 1}"] = controls[i];
        }

        // An explicit label takes precedence over the library name.
        using var reader = new StringReader(netlist);
        while (reader.ReadLine() is { } line)
        {
            var text = line.TrimStart();
            if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;

            var fields = text[prefix.Length..].Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (fields.Length == 2) names[fields[0]] = fields[1];
        }
        return names;
    }

    public static string Label(string part, string? name) => name is null ? part : $"{name} ({part})";
}
