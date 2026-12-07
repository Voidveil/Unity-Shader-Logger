param($In="W:\Unity\HibikiAvatarTesting\Assets",$Out="W:\Unity\HibikiAvatarTesting\ShaderLogs_Offline")
md -Force $Out|Out-Null;$mats=Get-ChildItem $In -Filter *.mat -Recurse
$mats|%{
$c=Get-Content $_.FullName -Raw;$l=@("File: $($_.FullName)","Keywords:")
if($c -match "m_ValidKeywords:\s*\r?\n((?:\s*-\s*.+\r?\n)+)"){$matches[1]-split"\r?\n"|?{$_-match"-\s*(.+)"}|%{$l+="  [+] $($matches[1])"}}
elseif($c -match "m_ShaderKeywords:\s*(.+)"){$matches[1].Trim()-split" "|?{$_}|%{$l+="  [+] $_"}}
if($c -match "m_SavedProperties:([\s\S]+)"){$l+="`nProperties:`n$($matches[1].Trim())"}
$l-join"`r`n"|Set-Content "$Out\Offline_$($_.BaseName).txt" -Encoding UTF8
};Write-Host "Scanned $($mats.Count) materials!" -ForegroundColor Green;ii $Out
