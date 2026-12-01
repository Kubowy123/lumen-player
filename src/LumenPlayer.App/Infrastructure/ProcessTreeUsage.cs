using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LumenPlayer.App.Infrastructure;

/// <summary>
/// Zbiera zużycie CPU i pamięci aplikacji razem z procesami potomnymi
/// (mpv, whisper, FFmpeg), aby pasek stanu pokazywał jedno użycie Lumen Playera.
/// </summary>
internal static class ProcessTreeUsage
{
    public static (TimeSpan CpuTime, long WorkingSetBytes) Sample()
    {
        var parentByPid = ReadParentMap();
        var pids = CollectTree(Environment.ProcessId, parentByPid);

        var cpuTime = TimeSpan.Zero;
        long workingSet = 0;
        foreach (var pid in pids)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                cpuTime += process.TotalProcessorTime;
                workingSet += process.WorkingSet64;
            }
            catch (ArgumentException)
            {
                // Proces zakończył się między odczytem listy a pobraniem danych.
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }
        }

        return (cpuTime, workingSet);
    }

    private static HashSet<int> CollectTree(int root, Dictionary<int, int> parentByPid)
    {
        var result = new HashSet<int> { root };
        var children = new Dictionary<int, List<int>>();
        foreach (var (pid, parent) in parentByPid)
        {
            if (!children.TryGetValue(parent, out var list))
            {
                list = [];
                children[parent] = list;
            }

            list.Add(pid);
        }

        var stack = new Stack<int>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            if (!children.TryGetValue(stack.Pop(), out var list))
            {
                continue;
            }

            foreach (var child in list)
            {
                if (result.Add(child))
                {
                    stack.Push(child);
                }
            }
        }

        return result;
    }

    private static Dictionary<int, int> ReadParentMap()
    {
        var map = new Dictionary<int, int>();
        var snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.TH32CS_SNAPPROCESS, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
        {
            return map;
        }

        try
        {
            var entry = new NativeMethods.PROCESSENTRY32W
            {
                dwSize = (uint)Marshal.SizeOf<NativeMethods.PROCESSENTRY32W>()
            };
            if (!NativeMethods.Process32First(snapshot, ref entry))
            {
                return map;
            }

            do
            {
                map[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
            }
            while (NativeMethods.Process32Next(snapshot, ref entry));
        }
        finally
        {
            NativeMethods.CloseHandle(snapshot);
        }

        return map;
    }
}
