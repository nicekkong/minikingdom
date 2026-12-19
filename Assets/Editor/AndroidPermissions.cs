using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

namespace MiniKingdom.EditorTools
{
    /// <summary>
    /// 안드로이드로 빌드할 때 진동 권한을 넣고 인터넷 권한을 막는다.
    /// Unity는 코드가 UnityEngine.Networking 이름을 쓰면 인터넷 권한을 넣는데, Input System과 URP가 편집기 연결 기능
    /// (UnityEngine.Networking.PlayerConnection) 때문에 그 이름을 쓴다. 게임은 통신하지 않으므로 여기서 지운다.
    /// </summary>
    public class AndroidPermissions : IPostGenerateGradleAndroidProject
    {
        const string Vibrate = "android.permission.VIBRATE";
        static readonly string[] Blocked = { "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE" };
        static readonly XNamespace Android = "http://schemas.android.com/apk/res/android", Tools = "http://schemas.android.com/tools";

        public int callbackOrder => 0;

        /// <summary>path: unityLibrary 폴더.</summary>
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            XDocument manifest = XDocument.Load(file);
            Apply(manifest);
            manifest.Save(file);
        }

        /// <summary>여러 번 불러도 결과가 같다.</summary>
        internal static void Apply(XDocument manifest)
        {
            XElement root = manifest.Root;
            root.Elements("uses-permission").Where(e => Named(e, Vibrate) || Blocked.Any(b => Named(e, b))).Remove();
            root.SetAttributeValue(XNamespace.Xmlns + "tools", Tools.NamespaceName);
            root.Add(new XElement("uses-permission", new XAttribute(Android + "name", Vibrate)));
            // 함께 들어오는 라이브러리가 요구해도 합칠 때 빠지게 한다.
            foreach (string name in Blocked) root.Add(new XElement("uses-permission", new XAttribute(Android + "name", name), new XAttribute(Tools + "node", "remove")));
        }

        static bool Named(XElement element, string name) => (string)element.Attribute(Android + "name") == name;
    }
}
