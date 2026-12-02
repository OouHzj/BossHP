// Adapted from HunterPie (Apache-2.0): MHWGame.GetMonsters,
// MHWMonster.GetMonsterHealthData, MHWGameUtils.ReadStringAsync and the three
// World maps that define MONSTER_LIST_ADDRESS. Only large-monster HP is retained.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BossHP
{
    internal sealed class WorldReader : IGameReader
    {
        private static readonly Dictionary<string, int> ListAddresses = new Dictionary<string, int>
        {
            { "421652", 0x0500AD00 },
            { "421740", 0x0500AD00 },
            { "421810", 0x0500CF40 }
        };

        public List<MonsterHp> Read(GameMemory memory)
        {
            string title = memory.WindowTitle.TrimEnd();
            int open = title.LastIndexOf('(');
            if (open < 0 || !title.EndsWith(")", StringComparison.Ordinal))
                throw new NotSupportedException("世界 · 等待窗口显示游戏版本");
            string revision = title.Substring(open + 1, title.Length - open - 2).Trim();
            int rva;
            if (!ListAddresses.TryGetValue(revision, out rva))
                throw new NotSupportedException("世界 · 暂无版本 " + revision + " 的血量地址表");

            const int slots = 128;
            long list = memory.Chain(memory.BaseAddress + rva, 0x38);
            byte[] components = memory.Bytes(list, slots * 8);
            var rows = new List<MonsterHp>();
            var seen = new HashSet<long>();
            for (int i = 0; i < slots; i++)
            {
                long component = BitConverter.ToInt64(components, i * 8);
                if (component == 0) continue;
                try
                {
                    long monster = memory.Pointer(component + 0x138);
                    if (monster == 0 || !seen.Add(monster)) continue;
                    long path = memory.Pointer(monster + 0x2A0);
                    string prefix = Encoding.ASCII.GetString(memory.Bytes(path + 0x0C, 6));
                    if (!prefix.StartsWith(@"em\em", StringComparison.Ordinal) || prefix[5] == 's') continue;
                    int id = memory.Int32(monster + 0x12280);
                    long health = memory.Pointer(monster + 0x7670);
                    byte[] values = memory.Bytes(health + 0x60, 8);
                    float maximum = BitConverter.ToSingle(values, 0);
                    float current = BitConverter.ToSingle(values, 4);
                    rows.Add(new MonsterHp(MonsterNames.Get("World", id), current, maximum));
                }
                catch (IOException)
                {
                    // Objects can despawn between reading the list and their HP.
                }
            }
            return rows;
        }
    }
}
