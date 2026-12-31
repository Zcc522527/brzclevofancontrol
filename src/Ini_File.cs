using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MyEcFanCtrl;

internal class Ini_File
{
	public string inipath;

	[DllImport("kernel32")]
	private static extern long WritePrivateProfileString(string section, string key, string val, string filePath);

	[DllImport("kernel32")]
	private static extern int GetPrivateProfileString(string section, string key, string def, StringBuilder retVal, int size, string filePath);

	public Ini_File(string INIPath)
	{
		inipath = INIPath;
	}

	public Ini_File()
	{
	}

	public void IniWriteValue(string Section, string Key, string Value)
	{
		if (string.IsNullOrEmpty(Section))
		{
			throw new ArgumentException("必须指定节点名称", "Section");
		}
		if (string.IsNullOrEmpty(Key))
		{
			throw new ArgumentException("必须指定键名称", "Key");
		}
		if (Value == null)
		{
			throw new ArgumentException("值不能为null", "Value");
		}
		WritePrivateProfileString(Section, Key, Value, inipath);
	}

	public int IniReadValue(string Section, string Key, ref string Value)
	{
		StringBuilder temp = new StringBuilder(500);
		if (string.IsNullOrEmpty(Section))
		{
			throw new ArgumentException("必须指定节点名称", "Section");
		}
		if (string.IsNullOrEmpty(Key))
		{
			throw new ArgumentException("必须指定键名称", "Key");
		}
		int i = GetPrivateProfileString(Section, Key, "", temp, 500, inipath);
		if (i != 0)
		{
			Value = temp.ToString();
		}
		else
		{
			Value = "";
		}
		temp = null;
		return i;
	}

	public bool ExistINIFile()
	{
		return File.Exists(inipath);
	}
}
