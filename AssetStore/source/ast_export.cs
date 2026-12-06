// Exports the Bitbox UI package to AssetStore/bitbox-ui-<version>.unitypackage with the Asset Store Tools'
// exporter, the way the Uploader's hybrid (UPM) package workflow does. Run with:
//   unity command script eval -- --code "$(cat AssetStore/source/ast_export.cs)"
// then check the archive with: tar -tzf AssetStore/bitbox-ui-<version>.unitypackage | head
var PACKAGE_PATH = "Packages/com.stefanwebb.bitbox-ui";

var BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy;
System.Type T(string n) => System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).FirstOrDefault(x => x != null);
object P(object o, string name) => o?.GetType().GetProperty(name, BF)?.GetValue(o) ?? o?.GetType().GetField(name, BF)?.GetValue(o);

var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PACKAGE_PATH + "/package.json");
if (info == null) return "Package not found: " + PACKAGE_PATH;
var file = "AssetStore/bitbox-ui-" + info.version + ".unitypackage";

var settingsT = T("AssetStoreTools.Exporter.DefaultExporterSettings");
var s = System.Activator.CreateInstance(settingsT, true);
settingsT.GetField("ExportPaths", BF).SetValue(s, new[] { PACKAGE_PATH });
settingsT.GetField("OutputFilename", BF).SetValue(s, file);
var exporter = System.Activator.CreateInstance(T("AssetStoreTools.Exporter.DefaultPackageExporter"), BF, null, new object[] { s }, null);
var task = (System.Threading.Tasks.Task)exporter.GetType().GetMethod("Export", BF, null, System.Type.EmptyTypes, null).Invoke(exporter, null);
await task;
var result = task.GetType().GetProperty("Result").GetValue(task);
UnityEditor.EditorUtility.ClearProgressBar();
return "Export success=" + P(result, "Success") + (P(result, "Exception") != null ? " | " + P(result, "Exception") : "")
     + " | " + file + (System.IO.File.Exists(file) ? " (" + new System.IO.FileInfo(file).Length + " bytes)" : "");
