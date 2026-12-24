$ErrorActionPreference='Stop'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
 foreach($dep in 'mscorlib','System','System.Drawing','System.Windows.Forms','System.Core'){
  [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$fx\$dep.dll")
 }
)
$code=[IO.File]::ReadAllText("$PSScriptRoot\ResolutionTray.cs").Replace([string][char]13,"")
$tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
$options=$options.WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
$c=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ResolutionTray',[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$refs,$options)
$ico=[IO.File]::OpenRead("$PSScriptRoot\ResolutionTray.ico")
try {
 $res=$c.CreateDefaultWin32Resources($true,$false,$null,$ico)
 $out=[IO.MemoryStream]::new()
 $result=$c.Emit($out,$null,$null,$res,$null,$null,[Threading.CancellationToken]::None)
 if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
 [IO.File]::WriteAllBytes("$PSScriptRoot\ResolutionTray.exe",$out.ToArray())
 Get-FileHash "$PSScriptRoot\ResolutionTray.exe"
}finally{$ico.Dispose()}


