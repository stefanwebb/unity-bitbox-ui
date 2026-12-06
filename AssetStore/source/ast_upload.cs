// Uploads AssetStore/bitbox-ui-<version>.unitypackage to the "Bitbox UI" draft as a hybrid (UPM) package,
// the same way the Uploader's hybrid package workflow does. Does not submit for review. Run with:
//   unity command script eval -- --code "$(cat AssetStore/source/ast_upload.cs)"
var PACKAGE_NAME = "Bitbox UI";                       // the draft's name on the Publisher Portal
var PACKAGE_PATH = "Packages/com.stefanwebb.bitbox-ui";

var BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy;
System.Type T(string n) => System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).FirstOrDefault(x => x != null);
var spT = T("AssetStoreTools.Uploader.Services.UploaderServiceProvider");
var sp = spT.GetProperty("Instance", BF).GetValue(null);
var getService = spT.GetMethods(BF).First(m => m.Name == "GetService" && m.IsGenericMethodDefinition);
object Svc(string iface) => getService.MakeGenericMethod(T(iface)).Invoke(sp, null);
async System.Threading.Tasks.Task<object> Call(object target, string method, params object[] args) {
    var task = (System.Threading.Tasks.Task)target.GetType().GetMethods(BF).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
    await task; return task.GetType().GetProperty("Result").GetValue(task);
}
object P(object o, string name) => o?.GetType().GetProperty(name, BF)?.GetValue(o) ?? o?.GetType().GetField(name, BF)?.GetValue(o);

var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PACKAGE_PATH + "/package.json");
if (info == null) return "Package not found: " + PACKAGE_PATH;
var FILE = System.IO.Path.GetFullPath("AssetStore/bitbox-ui-" + info.version + ".unitypackage");
if (!System.IO.File.Exists(FILE)) return "File not found (run ast_export.cs first): " + FILE;

var auth = Svc("AssetStoreTools.Uploader.Services.Api.IAuthenticationService");
var resp = await Call(auth, "AuthenticateWithSessionToken");
if (!(bool)P(resp, "Success")) resp = await Call(auth, "AuthenticateWithCloudToken");
if (!(bool)P(resp, "Success")) return "Sign-in failed: " + P(resp, "Exception");

var dl = Svc("AssetStoreTools.Uploader.Services.Api.IPackageDownloadingService");
dl.GetType().GetMethod("ClearPackageData", BF)?.Invoke(dl, null);
var pr = await Call(dl, "GetPackageData");
object pkg = null;
foreach (var p in (System.Collections.IEnumerable)P(pr, "Packages")) if ((string)P(p, "Name") == PACKAGE_NAME) pkg = p;
if (pkg == null) return "Draft not found: " + PACKAGE_NAME + " (create it on the Publisher Portal first)";
if ((string)P(pkg, "Status") != "draft") return "Refusing: package status is " + P(pkg, "Status") + ", not draft";

var settingsT = T("AssetStoreTools.Api.UnityPackageUploadSettings");
var s = System.Activator.CreateInstance(settingsT, true);
settingsT.GetProperty("VersionId").SetValue(s, (string)P(pkg, "VersionId"));
settingsT.GetProperty("UnityPackagePath").SetValue(s, FILE);
// Hybrid package root: the package manifest, as HybridPackageWorkflow sets it.
settingsT.GetProperty("RootGuid").SetValue(s, UnityEditor.AssetDatabase.AssetPathToGUID(PACKAGE_PATH + "/package.json"));
settingsT.GetProperty("RootPath").SetValue(s, info.assetPath);
settingsT.GetProperty("ProjectPath").SetValue(s, info.name);
var uploader = System.Activator.CreateInstance(T("AssetStoreTools.Api.UnityPackageUploader"), BF, null, new object[] { s }, null);

var up = Svc("AssetStoreTools.Uploader.Services.Api.IPackageUploadingService");
var result = await Call(up, "UploadPackage", uploader, new System.Progress<float>());
return "Upload " + P(result, "Status") + " | success=" + P(result, "Success") + (P(result, "Exception") != null ? " | " + P(result, "Exception") : "")
     + " | draft=" + PACKAGE_NAME + " versionId=" + P(pkg, "VersionId") + " | file=" + System.IO.Path.GetFileName(FILE) + " (" + new System.IO.FileInfo(FILE).Length + " bytes)";
