using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

partial class Luma {
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // Keep the native title bar, system menu, resizing and snap layouts.
    void ApplyWindowTheme(){
        var hwnd=new WindowInteropHelper(this).Handle;
        if(hwnd==IntPtr.Zero||SystemParameters.HighContrast)return;
        int dark=1,caption=0x001A1413,text=0x00F9F6F5,border=0x00342B29;
        try{
            if(DwmSetWindowAttribute(hwnd,20,ref dark,4)<0)
                DwmSetWindowAttribute(hwnd,19,ref dark,4);
            // Windows 11 uses COLORREF (BGR); earlier systems ignore these attributes.
            DwmSetWindowAttribute(hwnd,35,ref caption,4);
            DwmSetWindowAttribute(hwnd,36,ref text,4);
            DwmSetWindowAttribute(hwnd,34,ref border,4);
        }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
    }
}
