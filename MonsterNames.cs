using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace BossHP
{
    internal static class MonsterNames
    {
        // Name entries are extracted from HunterPie's MIT-licensed zh-cn localization.
        private static readonly Dictionary<string, string> Names = Load();

        private static Dictionary<string, string> Load()
        {
            var names = new Dictionary<string, string>();
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MonsterNames.txt"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = line.Split('|');
                    names.Add(fields[0] + "|" + fields[1], fields[2]);
                }
            }
            return names;
        }

        public static string Get(string game, int id)
        {
            string number = id.ToString(CultureInfo.InvariantCulture);
            string name;
            return Names.TryGetValue(game + "|" + number, out name) ? name : "大型怪物 #" + number;
        }
    }
}
