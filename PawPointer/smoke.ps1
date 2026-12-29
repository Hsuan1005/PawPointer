# 開發用：實測成品的記憶體、暫停/繼續、結束與強制關閉後的鼠標還原
Add-Type @'
using System;using System.Runtime.InteropServices;
public class U{[DllImport("user32")]public static extern IntPtr LoadCursor(IntPtr h,int id);
[DllImport("user32")]public static extern bool GetIconInfo(IntPtr h,out I i);
[DllImport("user32",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string n);
[DllImport("user32")]public static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
public struct I{public bool F;public int X,Y;public IntPtr M,C;}}
'@
function Hot { $i=New-Object U+I; [void][U]::GetIconInfo([U]::LoadCursor(0,32512),[ref]$i); "$($i.X),$($i.Y)" }
function Msg($m){ [int][U]::SendMessage([U]::FindWindow('PawPointer.Pet',[NullString]::Value),$m,0,0) }
function Mem($t){ "--- $t"; Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "Name LIKE 'PawPointer%'" | ForEach-Object { $c=(Get-CimInstance Win32_Process -Filter "ProcessId=$($_.IDProcess)").CommandLine -replace '.*exe"?\s*',''; "{0,-14} WS {1:0.0}  private WS {2:0.0}  private bytes {3:0.0} MB" -f $c,($_.WorkingSet/1MB),($_.WorkingSetPrivate/1MB),($_.PrivateBytes/1MB) } }
$exe="$PSScriptRoot\dist\PawPointer.exe"
"before      $(Hot)"; $p=Start-Process $exe '--tray' -PassThru; Start-Sleep 3
"running     $(Hot) state=$(Msg 0x8004)"; Mem 'after 3s'
[void](Msg 0x8002); "paused      $(Hot) state=$(Msg 0x8004)"
[void](Msg 0x8002); "resumed     $(Hot) state=$(Msg 0x8004)"
$g0=$p.HandleCount; Start-Sleep 20; $p.Refresh(); Mem 'after 25s'; "handles $g0 -> $($p.HandleCount)"
[void](Msg 0x8003); Start-Sleep 1.5; "quit        $(Hot) left=$(@(Get-Process PawPointer -EA SilentlyContinue).Count)"
$p=Start-Process $exe '--tray' -PassThru; Start-Sleep 2; $r=Hot; Stop-Process -Id $p.Id -Force; Start-Sleep 1.5
"force kill  $r -> $(Hot) left=$(@(Get-Process PawPointer -EA SilentlyContinue).Count)"
