using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

namespace MiniKingdom.EditorTools
{
    /// <summary>안드로이드로 빌드할 때 진동 권한을 넣는다. 다른 권한은 건드리지 않는다.</summary>
    public class VibratePermission : IPostGenerateGradleAndroidProject
    {
        public const string Name = "android.permission.VIBRATE";
        static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 0;

        /// <summary>path: unityLibrary 폴더.</summary>
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            XDocument manifest = XDocument.Load(file);
            if (Add(manifest)) manifest.Save(file);
        }

        /// <summary>권한이 없을 때만 넣는다. 넣었으면 true.</summary>
        internal static bool Add(XDocument manifest)
        {
            if (manifest.Root.Elements("uses-permission").Any(e => (string)e.Attribute(Android + "name") == Name)) return false;
            manifest.Root.Add(new XElement("uses-permission", new XAttribute(Android + "name", Name)));
            return true;
        }
    }
}
