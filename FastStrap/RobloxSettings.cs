using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Xml.XPath;

namespace FastStrap;

public static class RobloxSettingsFile
{
    static string RobloxDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");

    public static string FilePath
    {
        get
        {
            try
            {
                var newest = Directory.Exists(RobloxDir)
                    ? Directory.GetFiles(RobloxDir, "GlobalBasicSettings_*.xml")
                        .Where(f => !Path.GetFileName(f).Contains("Studio", StringComparison.OrdinalIgnoreCase))
                        .Select(f => (file: f, n: int.TryParse(Path.GetFileNameWithoutExtension(f).Split('_').Last(), out var v) ? v : -1))
                        .Where(x => x.n >= 0).OrderByDescending(x => x.n).Select(x => x.file).FirstOrDefault()
                    : null;
                if (newest != null) return newest;
            }
            catch { }
            return Path.Combine(RobloxDir, "GlobalBasicSettings_13.xml");
        }
    }

    const string Template = """
<?xml version="1.0" encoding="utf-8"?>
<roblox xmlns:xmime="http://www.w3.org/2005/05/xmlmime" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:noNamespaceSchemaLocation="http://www.roblox.com/roblox.xsd" version="4">
	<External>null</External>
	<External>nil</External>
	<Item class="UserGameSettings" referent="RBX17633EFA9BBD402199582E10A8C7E8F2">
		<Properties>
			<int name="FramerateCap">60</int>
			<token name="SavedQualityLevel">2</token>
			<float name="MouseSensitivity">1</float>
			<bool name="VREnabled">false</bool>
			<float name="PreferredTransparency">1</float>
			<bool name="ReducedMotion">false</bool>
			<token name="PreferredTextSize">1</token>
		</Properties>
	</Item>
</roblox>
""";

    public static string Apply(Settings s)
    {
        if (s.FpsCap <= 0 && s.QualityLevel <= 0) return "";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, Template);

            var attrs = File.GetAttributes(FilePath);
            bool readOnly = attrs.HasFlag(FileAttributes.ReadOnly);
            if (readOnly) File.SetAttributes(FilePath, attrs & ~FileAttributes.ReadOnly);

            var backup = FilePath + ".faststrap-backup";
            if (!File.Exists(backup)) File.Copy(FilePath, backup);

            var doc = XDocument.Load(FilePath);
            var props = doc.XPathSelectElement("//Item[@class='UserGameSettings']/Properties");
            if (props == null) return T("Couldn't find the settings section in Roblox's settings file.");

            if (s.FpsCap > 0) Set(props, "int", "FramerateCap", s.FpsCap.ToString());
            if (s.QualityLevel > 0) Set(props, "token", "SavedQualityLevel", s.QualityLevel.ToString());
            doc.Save(FilePath);

            if (readOnly) File.SetAttributes(FilePath, File.GetAttributes(FilePath) | FileAttributes.ReadOnly);
            return "";
        }
        catch (Exception ex) { return T("Couldn't update Roblox's settings file:") + " " + ex.Message; }
    }

    static void Set(XElement props, string type, string name, string value)
    {
        var el = props.Elements(type).FirstOrDefault(e => (string?)e.Attribute("name") == name);
        if (el == null)
        {
            el = new XElement(type, new XAttribute("name", name));
            props.AddFirst(el);
        }
        el.Value = value;
    }
}
