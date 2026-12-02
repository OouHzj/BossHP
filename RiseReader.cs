// Adapted from HunterPie (Apache-2.0): MHRGame, MHRPlayer, MHRMonster, MHRiseUtils,
// MHRCrypto and the MonsterHunterRise version maps. Reduced to reading large-monster HP.
using System;
using System.Collections.Generic;
using System.IO;

namespace BossHP
{
    internal sealed class RiseReader : IGameReader
    {
        private sealed class Layout
        {
            public readonly int StageRva;
            public readonly int MonstersRva;
            public readonly int IdOffset;
            public readonly int HealthOffset;
            public readonly bool PlainHealth;

            public Layout(int stageRva, int monstersRva, int idOffset, int healthOffset, bool plainHealth = false)
            {
                StageRva = stageRva;
                MonstersRva = monstersRva;
                IdOffset = idOffset;
                HealthOffset = healthOffset;
                PlainHealth = plainHealth;
            }
        }

        // Match the Windows executable's four-part file version, as HunterPie does.
        private static readonly Dictionary<string, Layout> Layouts = new Dictionary<string, Layout>
        {
            { "3.6.1.1",  new Layout(0x0C0230B8, 0x0C01EBC0, 0x274, 0x2A0) },
            { "3.9.0.0",  new Layout(0x0C059C28, 0x0C055C60, 0x274, 0x2A0) },
            { "3.9.1.0",  new Layout(0x0C059C28, 0x0C055C60, 0x274, 0x2A0) },
            { "10.0.2.0", new Layout(0x0E95C6B8, 0x0EA1B320, 0x2C4, 0x2F8) },
            { "10.0.3.0", new Layout(0x0E95C778, 0x0EA1B400, 0x2C4, 0x2F8) },
            { "11.0.1.0", new Layout(0x0EE59B20, 0x0EE4C370, 0x2C4, 0x2F8) },
            { "11.0.2.0", new Layout(0x0EE59BC0, 0x0EE4C410, 0x2C4, 0x2F8) },
            { "12.0.0.0", new Layout(0x0F126578, 0x0F127EB0, 0x2D4, 0x308) },
            { "12.0.1.1", new Layout(0x0F126D08, 0x0F128618, 0x2D4, 0x308) },
            { "13.0.0.0", new Layout(0x0F3F2780, 0x0F4B3878, 0x2D4, 0x308) },
            { "13.0.0.1", new Layout(0x0F3F27E0, 0x0F4B38E8, 0x2D4, 0x308) },
            { "14.0.0.0", new Layout(0x0F6E8E50, 0x0F6EBE10, 0x2D4, 0x308) },
            { "15.0.0.0", new Layout(0x0FAAE848, 0x0FAAB768, 0x2D4, 0x308) },
            { "15.0.1.0", new Layout(0x0FAD83B8, 0x0FAD52D8, 0x2D4, 0x308) },
            { "16.0.0.0", new Layout(0x0FB357B0, 0x0FBF4700, 0x2D4, 0x308) },
            { "16.0.1.0", new Layout(0x0FB36D58, 0x0FBF5940, 0x2D4, 0x308) },
            { "16.0.1.1", new Layout(0x0FB36D78, 0x0FBF5960, 0x2D4, 0x308) },
            { "16.0.2.0", new Layout(0x0F6E9268, 0x0F6ED1B8, 0x2D4, 0x308, true) }
        };

        public List<MonsterHp> Read(GameMemory memory)
        {
            Layout layout;
            if (!Layouts.TryGetValue(memory.FileVersion, out layout))
                throw new NotSupportedException("《崛起》版本 " + memory.FileVersion + " 暂无匹配的血量地址表。");

            var result = new List<MonsterHp>();
            long stage = memory.Pointer(memory.BaseAddress + layout.StageRva);
            if (stage == 0)
                return result;
            int stageType = memory.Int32(stage + 0x60);
            bool inTrainingRoom = stageType == 4 && memory.Int32(stage + 0x64) == 5;
            if ((stageType < 5 || stageType > 11) && !inTrainingRoom)
                return result;

            long array = memory.Chain(memory.BaseAddress + layout.MonstersRva, 0x80, 0x10, 0);
            int count = Math.Min(5, memory.Int32(array + 0x1C));
            var seen = new HashSet<long>();
            for (int i = 0; i < count; ++i)
            {
                try
                {
                    long monster = memory.Pointer(array + 0x20 + i * 8);
                    if (monster == 0 || !seen.Add(monster))
                        continue;
                    int id = memory.Int32(monster + layout.IdOffset);
                    long component = memory.Chain(monster + layout.HealthOffset, 0x48, 0x10, 0x20, 0x10, 0x20, 0);
                    long health = memory.Chain(component + 0x10, 0x18, 0);
                    float maximum = memory.Single(component + 0x18);
                    float current = layout.PlainHealth ? memory.Single(health + 0x18) : ReadLegacyHealth(memory, health);
                    result.Add(new MonsterHp(MonsterNames.Get("Rise", id), current, maximum));
                }
                catch (IOException)
                {
                    // One despawning monster must not hide the remaining monsters.
                }
            }
            return result;
        }

        // Before 16.0.2.0 the game stored four alternate values with a key and index.
        // Read the three fields together so they come from the same sample.
        private static float ReadLegacyHealth(GameMemory memory, long health)
        {
            byte[] sample = memory.Bytes(health + 0x14, 24);
            uint key = BitConverter.ToUInt32(sample, 0);
            int index = BitConverter.ToInt32(sample, 4) & 3;
            int start = 8 + index * 4;
            unchecked
            {
                uint mix = 3 * key;
                byte[] decoded = new byte[4];
                decoded[0] = DecodeByte(sample[start],     (byte)mix);
                decoded[1] = DecodeByte(sample[start + 1], (byte)((mix + 4) >> 8));
                decoded[2] = DecodeByte(sample[start + 2], (byte)((mix + 4) >> 16));
                decoded[3] = DecodeByte(sample[start + 3], (byte)((mix + 12) >> 24));
                return BitConverter.ToSingle(decoded, 0);
            }
        }

        private static byte DecodeByte(byte value, byte mask)
        {
            return unchecked((byte)((value + mask) ^ (mask * 0x3F)));
        }
    }
}
