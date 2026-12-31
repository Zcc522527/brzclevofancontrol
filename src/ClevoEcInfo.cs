using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MyEcFanCtrl;

public class ClevoEcInfo
{
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate bool DlgClsInitIo();

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate ECData2 DlgClsGetTempFanDuty(int fanNr);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void DlgClsSetFanDuty2(int p1, int p2);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void DlgClsSetFanDutyAuto(int p1);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate int DlgClsGetFanCount();

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate int DlgClsGetCpuFanRpm();

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate int DlgClsGetGpuFanRpm();

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate string DlgClsGetEcVersion();

	private IntPtr pDll;

	private IntPtr pInitIo;

	private IntPtr pGetTempFanDuty;

	private IntPtr pSetFanDuty;

	private IntPtr pSetFanDutyAuto;

	private IntPtr pGetFanCount;

	private IntPtr pGetCpuFanRpm;

	private IntPtr pGetGpuFanRpm;

	private IntPtr pGetEcVersion;

	private DlgClsInitIo dlgInitIo;

	private DlgClsGetTempFanDuty dlgGetTempFanDuty;

	private DlgClsSetFanDuty2 dlgSetFanDuty;

	private DlgClsSetFanDutyAuto dlgSetFanDutyAuto;

	private DlgClsGetFanCount dlgGetFanCount;

	private DlgClsGetCpuFanRpm dlgGetCpuFanRpm;

	private DlgClsGetGpuFanRpm dlgGetGpuFanRpm;

	private DlgClsGetEcVersion dlgGetEcVersion;

	private bool disposedValue = false;

	public ClevoEcInfo()
	{
		Init();
	}

	private void Init()
	{
		// 1.7.0：驱动不再依赖目录里手工放置的 DLL，先由内置资源释放/就位并设好 DLL 搜索目录
		string dllFilePath = EcDriverBootstrap.Prepare();
		if (!File.Exists(dllFilePath))
		{
			throw new Exception("内置 EC 驱动未就位: " + dllFilePath);
		}
		pDll = NativeMethods.LoadLibrary(dllFilePath);
		if (pDll == IntPtr.Zero)
		{
			int err = Marshal.GetLastWin32Error();
			throw new Exception("加载 EC 驱动失败: " + dllFilePath + "（Win32 错误 " + err + "）\r\n" +
				"内置 EC 驱动已尝试释放，若仍失败请在主界面点击「安装内置驱动」并重试");
		}
		pInitIo = NativeMethods.GetProcAddress(pDll, "InitIo");
		pGetTempFanDuty = NativeMethods.GetProcAddress(pDll, "GetTempFanDuty");
		pSetFanDuty = NativeMethods.GetProcAddress(pDll, "SetFanDuty");
		pSetFanDutyAuto = NativeMethods.GetProcAddress(pDll, "SetFanDutyAuto");
		pGetFanCount = NativeMethods.GetProcAddress(pDll, "GetFanCount");
		pGetCpuFanRpm = NativeMethods.GetProcAddress(pDll, "GetCpuFanRpm");
		pGetGpuFanRpm = NativeMethods.GetProcAddress(pDll, "GetGpuFanRpm");
		pGetEcVersion = NativeMethods.GetProcAddress(pDll, "GetECVersion");
		if (pInitIo == IntPtr.Zero || pGetTempFanDuty == IntPtr.Zero || pSetFanDuty == IntPtr.Zero || pSetFanDutyAuto == IntPtr.Zero)
		{
			throw new Exception("Can't find methods");
		}
		dlgInitIo = (DlgClsInitIo)Marshal.GetDelegateForFunctionPointer(pInitIo, typeof(DlgClsInitIo));
		dlgGetTempFanDuty = (DlgClsGetTempFanDuty)Marshal.GetDelegateForFunctionPointer(pGetTempFanDuty, typeof(DlgClsGetTempFanDuty));
		dlgSetFanDuty = (DlgClsSetFanDuty2)Marshal.GetDelegateForFunctionPointer(pSetFanDuty, typeof(DlgClsSetFanDuty2));
		dlgSetFanDutyAuto = (DlgClsSetFanDutyAuto)Marshal.GetDelegateForFunctionPointer(pSetFanDutyAuto, typeof(DlgClsSetFanDutyAuto));
		dlgGetFanCount = (DlgClsGetFanCount)Marshal.GetDelegateForFunctionPointer(pGetFanCount, typeof(DlgClsGetFanCount));
		dlgGetCpuFanRpm = (DlgClsGetCpuFanRpm)Marshal.GetDelegateForFunctionPointer(pGetCpuFanRpm, typeof(DlgClsGetCpuFanRpm));
		dlgGetGpuFanRpm = (DlgClsGetGpuFanRpm)Marshal.GetDelegateForFunctionPointer(pGetGpuFanRpm, typeof(DlgClsGetGpuFanRpm));
		dlgGetEcVersion = (DlgClsGetEcVersion)Marshal.GetDelegateForFunctionPointer(pGetEcVersion, typeof(DlgClsGetEcVersion));
		bool theResult = dlgInitIo();
		// 1.7.1：InitIo 返回 false 说明 EC 驱动服务没就绪，必须抛出来，否则界面显示“EC 正常”但所有读取都失败
		frmMain.WriteLog("[EcDriver] InitIo=" + theResult);
		if (!theResult)
		{
			throw new Exception("EC 初始化失败（InitIo 返回 false）：EC 驱动服务可能未安装或未运行，请点击「安装内置驱动」安装后重试");
		}
	}

	private int GetRPM(int ticks)
	{
		if (ticks == 0)
		{
			return 0;
		}
		return 2162688 / ticks;
	}

	public int GetFanCount()
	{
		return dlgGetFanCount();
	}

	public int GetCpuFanRpm()
	{
		return GetRPM(dlgGetCpuFanRpm());
	}

	public int GetGpuFanRpm()
	{
		return GetRPM(dlgGetGpuFanRpm());
	}

	public ECData2 GetECData(int fanNr)
	{
		return dlgGetTempFanDuty(fanNr);
	}

	public void SetFanSpeed(int fanNr, int fanSpeedPercentage)
	{
		dlgSetFanDuty(fanNr, fanSpeedPercentage * 255 / 100);
	}

	public void SetFanAuto(int fanNr)
	{
		dlgSetFanDutyAuto(fanNr);
	}

	public int GetTemperatureRemote(int fanNr)
	{
		int ret = 0;
		return GetECData(fanNr).Remote;
	}

	public int GetFanDuty(int fanNr)
	{
		int ret = 0;
		return GetECData(fanNr).FanDuty;
	}

	public int GetFanPower(int fanNr)
	{
		return GetFanDuty(fanNr) * 100 / 255;
	}

	public string GetEcVersion()
	{
		return dlgGetEcVersion();
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			disposedValue = true;
		}
	}

	public void Dispose()
	{
		Dispose(disposing: true);
	}
}
