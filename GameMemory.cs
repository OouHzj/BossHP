using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BossHP
{
    internal interface IGameReader
    {
        List<MonsterHp> Read(GameMemory memory);
    }

    internal sealed class MonsterHp
    {
        public readonly string Name;
        public readonly float Current;
        public readonly float Maximum;

        public MonsterHp(string name, float current, float maximum)
        {
            Name = name;
            Current = current;
            Maximum = maximum;
        }

        public bool IsAlive
        {
            get { return Current > 0 && Current <= Maximum && !float.IsInfinity(Maximum); }
        }
    }

    internal sealed class GameMemory : IDisposable
    {
        private const uint ProcessQueryInformation = 0x0400;
        private const uint ProcessVmRead = 0x0010;
        private readonly SafeProcessHandle handle;
        private readonly Process process;

        public long BaseAddress { get; private set; }
        public string FileVersion { get; private set; }
        public string WindowTitle
        {
            get { process.Refresh(); return process.MainWindowTitle; }
        }

        public GameMemory(Process process)
        {
            this.process = process;
            using (ProcessModule module = process.MainModule)
            {
                if (module == null) throw new InvalidOperationException("等待游戏加载。");
                BaseAddress = module.BaseAddress.ToInt64();
                FileVersion = (module.FileVersionInfo.FileVersion ?? "").Trim();
            }
            handle = OpenProcess(ProcessQueryInformation | ProcessVmRead, false, process.Id);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(error);
            }
        }

        public byte[] Bytes(long address, int count)
        {
            if (address < 65536 || count < 0)
                throw new IOException("游戏数据暂不可读。");
            byte[] buffer = new byte[count];
            UIntPtr received;
            if (!ReadProcessMemory(handle, new IntPtr(address), buffer, (UIntPtr)(uint)count, out received)
                || received.ToUInt64() != (ulong)count)
                throw new IOException("游戏数据暂不可读。");
            return buffer;
        }

        public int Int32(long address) { return BitConverter.ToInt32(Bytes(address, 4), 0); }
        public long Pointer(long address) { return BitConverter.ToInt64(Bytes(address, 8), 0); }
        public float Single(long address) { return BitConverter.ToSingle(Bytes(address, 4), 0); }

        public long Chain(long address, params int[] offsets)
        {
            foreach (int offset in offsets)
            {
                long pointer = Pointer(address);
                if (pointer < 65536)
                    throw new IOException("游戏对象尚未载入。");
                address = checked(pointer + offset);
            }
            return address;
        }

        public void Dispose() { handle.Dispose(); }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(SafeProcessHandle process, IntPtr address,
            [Out] byte[] buffer, UIntPtr size, out UIntPtr received);
    }
}
