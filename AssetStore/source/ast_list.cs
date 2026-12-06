var BF = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy;
System.Type T(string n) => System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).FirstOrDefault(x => x != null);
var spT = T("AssetStoreTools.Uploader.Services.UploaderServiceProvider");
var sp = spT.GetProperty("Instance", BF).GetValue(null);
var getService = spT.GetMethods(BF).First(m => m.Name == "GetService" && m.IsGenericMethodDefinition);
object Svc(string iface) => getService.MakeGenericMethod(T(iface)).Invoke(sp, null);
async System.Threading.Tasks.Task<object> Call(object target, string method) {
    var task = (System.Threading.Tasks.Task)target.GetType().GetMethod(method, BF).Invoke(target, null);
    await task; return task.GetType().GetProperty("Result").GetValue(task);
}
object P(object o, string name) => o?.GetType().GetProperty(name, BF)?.GetValue(o) ?? o?.GetType().GetField(name, BF)?.GetValue(o);

var auth = Svc("AssetStoreTools.Uploader.Services.Api.IAuthenticationService");
var how = "session token";
var resp = await Call(auth, "AuthenticateWithSessionToken");
if (!(bool)P(resp, "Success")) { how = "Unity account (cloud token)"; resp = await Call(auth, "AuthenticateWithCloudToken"); }
if (!(bool)P(resp, "Success")) return "Sign-in failed: " + P(resp, "Exception");
var user = P(resp, "User");
var r = "Signed in via " + how + " | publisher: " + P(user, "Name") + " (id " + P(user, "PublisherId") + ")\n";

var dl = Svc("AssetStoreTools.Uploader.Services.Api.IPackageDownloadingService");
dl.GetType().GetMethod("ClearPackageData", BF)?.Invoke(dl, null);
var pr = await Call(dl, "GetPackageData");
if (!(bool)P(pr, "Success")) return r + "Package list failed: " + P(pr, "Exception");
foreach (var p in (System.Collections.IEnumerable)P(pr, "Packages"))
    r += "- " + P(p, "Name") + " | status=" + P(p, "Status") + " | category=" + P(p, "Category") + " | packageId=" + P(p, "PackageId") + " | versionId=" + P(p, "VersionId") + "\n";
return r;
