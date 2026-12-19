param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
# The same compiler ships in Windows 10 and 11. No DX SDK or graphics device
# is needed at build time, and the app loads only the finished bytecode.
if (-not ('HairCompiler' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Runtime.InteropServices;
public static class HairCompiler {
    [ComImport, Guid("8BA5FB08-5195-40E2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Blob {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] UIntPtr GetBufferSize();
    }
    [DllImport("d3dcompiler_47.dll", ExactSpelling=true)]
    static extern int D3DCompile(byte[] source, UIntPtr length, string name, IntPtr defines,
        IntPtr include, string entry, string profile, uint options, uint effects, out Blob code, out Blob errors);

    public static void Write(string input, string output, string entry) {
        byte[] source = File.ReadAllBytes(input);
        Blob code, errors;
        int result = D3DCompile(source, (UIntPtr)source.Length, input, IntPtr.Zero, IntPtr.Zero,
            entry, "cs_5_0", 1 << 15, 0, out code, out errors);
        try {
            if (result < 0 && errors != null)
                throw new Exception(Marshal.PtrToStringAnsi(errors.GetBufferPointer()));
            Marshal.ThrowExceptionForHR(result);
            byte[] bytes = new byte[code.GetBufferSize().ToUInt32()];
            Marshal.Copy(code.GetBufferPointer(), bytes, 0, bytes.Length);
            File.WriteAllBytes(output, bytes);
        } finally {
            if (code != null) Marshal.ReleaseComObject(code);
            if (errors != null) Marshal.ReleaseComObject(errors);
        }
    }
}
"@
}
$path=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
[HairCompiler]::Write("$PSScriptRoot/Hair.hlsl", $path, 'Fringe')
foreach($stage in 'Layers','Compose') {
    [HairCompiler]::Write("$PSScriptRoot/$stage.hlsl",[IO.Path]::Combine([IO.Path]::GetDirectoryName($path),"$stage.cso"),$stage)
}
