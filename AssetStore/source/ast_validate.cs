// Runs the Asset Store validator on the Bitbox UI package, the way the Uploader's hybrid (UPM) package
// workflow does. Run with: unity command script eval -- --code "$(cat AssetStore/source/ast_validate.cs)"
var PACKAGE_PATH = "Packages/com.stefanwebb.bitbox-ui";
var CATEGORY = "Tools/GUI";

var BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy;
System.Type T(string n) => System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).FirstOrDefault(x => x != null);
object P(object o, string name) => o?.GetType().GetProperty(name, BF)?.GetValue(o) ?? o?.GetType().GetField(name, BF)?.GetValue(o);

var settingsT = T("AssetStoreTools.Validator.Data.CurrentProjectValidationSettings");
var settings = System.Activator.CreateInstance(settingsT, true);
settingsT.GetField("Category", BF).SetValue(settings, CATEGORY);
settingsT.GetField("ValidationPaths", BF).SetValue(settings, new System.Collections.Generic.List<string> { PACKAGE_PATH });
settingsT.GetField("ValidationType", BF).SetValue(settings, System.Enum.Parse(T("AssetStoreTools.Validator.Data.ValidationType"), "UnityPackage"));

var validatorT = T("AssetStoreTools.Validator.CurrentProjectValidator");
var validator = System.Activator.CreateInstance(validatorT, BF, null, new object[] { settings }, null);
var result = validatorT.GetMethod("Validate", BF).Invoke(validator, null);

var r = "Validation status: " + P(result, "Status") + " | compile errors: " + P(result, "HadCompilationErrors") + (P(result, "Exception") != null ? " | exception: " + P(result, "Exception") : "") + "\n";
var counts = new System.Collections.Generic.Dictionary<string, int>();
foreach (var test in (System.Collections.IEnumerable)P(result, "Tests")) {
    var res = P(test, "Result");
    var status = P(res, "Status")?.ToString() ?? "?";
    counts[status] = counts.TryGetValue(status, out var c) ? c + 1 : 1;
    if (status == "Pass") continue;
    r += "[" + status + "] " + P(test, "Title") + "\n";
    int n = (int)P(res, "MessageCount");
    for (int i = 0; i < n; i++) {
        var msg = res.GetType().GetMethod("GetMessage", BF).Invoke(res, new object[] { i });
        r += "    " + msg.GetType().GetMethod("GetText", BF).Invoke(msg, null) + "\n";
    }
}
return r + "Totals: " + string.Join(", ", counts.Select(kv => kv.Key + "=" + kv.Value));
