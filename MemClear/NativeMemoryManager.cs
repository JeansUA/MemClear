using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MemClear
{
    public static class NativeMemoryManager
    {
        #region P/Invoke

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int InfoClass, IntPtr info, int length);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetSystemFileCacheSize(IntPtr minimumFileCacheSize, IntPtr maximumFileCacheSize, int flags);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges, ref TOKEN_PRIVILEGES newState, int bufferLength, IntPtr previousState, IntPtr returnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        #endregion

        #region Constants

        private const int SystemMemoryListInformation = 80;
        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_SET_QUOTA = 0x0100;

        #endregion

        #region Structs

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID_AND_ATTRIBUTES
        {
            public LUID Luid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID_AND_ATTRIBUTES Privileges;
        }

        private enum SYSTEM_MEMORY_LIST_COMMAND
        {
            MemoryFlushModifiedList = 3,
            MemoryPurgeStandbyList = 4,
            MemoryPurgeLowPriorityStandbyList = 5
        }

        #endregion

        private static bool EnablePrivilege(string privilegeName)
        {
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out IntPtr tokenHandle))
                return false;

            try
            {
                if (!LookupPrivilegeValue(null, privilegeName, out LUID luid))
                    return false;

                var tp = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Privileges = new LUID_AND_ATTRIBUTES
                    {
                        Luid = luid,
                        Attributes = SE_PRIVILEGE_ENABLED
                    }
                };

                return AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally
            {
                CloseHandle(tokenHandle);
            }
        }

        private static (bool, string) ExecuteMemoryListCommand(SYSTEM_MEMORY_LIST_COMMAND command, string operationName)
        {
            if (!EnablePrivilege("SeProfileSingleProcessPrivilege"))
                return (false, $"{operationName}: 권한 획득 실패 (관리자 권한 필요)");

            IntPtr buffer = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                Marshal.WriteInt32(buffer, (int)command);
                int result = NtSetSystemInformation(SystemMemoryListInformation, buffer, sizeof(int));

                if (result < 0)
                    return (false, $"{operationName}: 실패 (NTSTATUS: 0x{result:X8})");

                return (true, $"{operationName}: 성공");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        public static (bool success, string message) ClearStandbyList()
        {
            return ExecuteMemoryListCommand(SYSTEM_MEMORY_LIST_COMMAND.MemoryPurgeStandbyList, "Standby List 클리어");
        }

        public static (bool success, string message) ClearModifiedPageList()
        {
            return ExecuteMemoryListCommand(SYSTEM_MEMORY_LIST_COMMAND.MemoryFlushModifiedList, "Modified Page List 클리어");
        }

        public static (bool success, string message) ClearWorkingSets()
        {
            int cleared = 0;
            int failed = 0;

            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    IntPtr hProcess = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_SET_QUOTA, false, process.Id);
                    if (hProcess != IntPtr.Zero)
                    {
                        if (EmptyWorkingSet(hProcess))
                            cleared++;
                        else
                            failed++;
                        CloseHandle(hProcess);
                    }
                    else
                    {
                        failed++;
                    }
                }
                catch
                {
                    failed++;
                }
                finally
                {
                    process.Dispose();
                }
            }

            return (true, $"Working Sets 클리어: {cleared}개 성공, {failed}개 스킵");
        }

        public static (bool success, string message) ClearSystemWorkingSet()
        {
            if (!EnablePrivilege("SeIncreaseQuotaPrivilege"))
                return (false, "System Working Set: 권한 획득 실패 (관리자 권한 필요)");

            IntPtr minSize = new IntPtr(-1);
            IntPtr maxSize = new IntPtr(-1);

            if (!SetSystemFileCacheSize(minSize, maxSize, 0))
            {
                int error = Marshal.GetLastWin32Error();
                return (false, $"System Working Set 클리어: 실패 (오류 코드: {error})");
            }

            return (true, "System Working Set 클리어: 성공");
        }
    }
}
