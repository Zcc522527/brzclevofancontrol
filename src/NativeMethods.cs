using System;
using System.Runtime.InteropServices;

namespace MyEcFanCtrl;

internal static class NativeMethods
{
	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern IntPtr LoadLibrary(string dllToLoad);

	[DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
	public static extern IntPtr GetProcAddress(IntPtr hModule, string procedureName);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern bool FreeLibrary(IntPtr hModule);

	// 把释放目录加入进程级 DLL 搜索路径（ClevoEcInfo.dll 内部用 LoadLibrary("ntport.dll") 动态加载）
	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetDllDirectory(string lpPathName);

	// 服务状态查询（只读：SC_MANAGER_CONNECT + SERVICE_QUERY_STATUS，普通用户即可）
	public const uint SC_MANAGER_CONNECT = 0x0001;
	public const uint SERVICE_QUERY_STATUS = 0x0004;
	public const uint SERVICE_RUNNING = 0x00000004;

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern IntPtr OpenSCManager(string machineName, string databaseName, uint desiredAccess);

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern IntPtr OpenService(IntPtr hSCManager, string serviceName, uint desiredAccess);

	[DllImport("advapi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool QueryServiceStatus(IntPtr hService, out SERVICE_STATUS status);

	[DllImport("advapi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool CloseServiceHandle(IntPtr hSCObject);

	[StructLayout(LayoutKind.Sequential)]
	public struct SERVICE_STATUS
	{
		public uint dwServiceType;
		public uint dwCurrentState;
		public uint dwControlsAccepted;
		public uint dwWin32ExitCode;
		public uint dwServiceSpecificExitCode;
		public uint dwCheckPoint;
		public uint dwWaitHint;
	}
}
