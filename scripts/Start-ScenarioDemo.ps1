param(
    [ValidateRange(1024,65535)][int]$Port = 5090,
    [switch]$Restart,
    [switch]$ConfigureAgent,
    [switch]$ResetTrialUsage
)
$ErrorActionPreference = 'Stop'
$workspaceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$runtimeRoot = Join-Path $workspaceRoot ".dotnet_home/mcp-demo-$Port"
$webRoot = Join-Path $workspaceRoot 'src/ChartQuill.WebPreview/wwwroot'
$assembly = Join-Path $workspaceRoot 'src/ChartQuill.WebPreview/bin/AgentMcp/ChartQuill.WebPreview.dll'
if (-not (Test-Path -LiteralPath $assembly)) {
    throw '找不到工作台构建产物。请先构建 WebPreview 宿主项目。'
}
if ($ResetTrialUsage) { $Restart = $true }
if ($ConfigureAgent) {
    $agentKey = Read-Host '模型 API Key' -AsSecureString
    try {
        $keyText = [System.Net.NetworkCredential]::new('', $agentKey).Password.Trim()
        if ([string]::IsNullOrWhiteSpace($keyText)) { throw 'API Key 为空，工作台尚未重启。' }
        $env:ChartQuill__Agent__ApiKey = $keyText
        $Restart = $true
    } finally {
        if ($agentKey) { $agentKey.Dispose() }
        $keyText = $null
    }
}
$baseAddress = "http://127.0.0.1:$Port"
$pidFile = Join-Path $runtimeRoot 'server.pid'
$appRoot = Join-Path $runtimeRoot 'app'
$runtimeAssembly = Join-Path $appRoot (Split-Path -Leaf $assembly)
function Test-EditorMcp {
    try {
        $body = '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-11-25","capabilities":{},"clientInfo":{"name":"chartquill-launcher","version":"1"}}}'
        $reply = Invoke-RestMethod "$baseAddress/mcp" -Method Post -TimeoutSec 2 -ContentType 'application/json' -Headers @{ Accept = 'application/json, text/event-stream' } -Body $body
        return $reply.result.serverInfo.name -eq 'chartquill-writer-demo' -and $reply.result.protocolVersion -eq '2025-11-25'
    } catch {
        return $false
    }
}

function Write-EditorAddresses {
    Write-Output "MCP $baseAddress/mcp"
    Write-Output "工作台 $baseAddress/scenario.html"
    try {
        $state = Invoke-RestMethod "$baseAddress/api/demo/agent/status" -TimeoutSec 2
        if (!$state.available) {
            $issue = $state.configurationIssue
            if (!$issue) { $issue = '模型 API 尚未配置。' }
            Write-Warning $issue
            Write-Output '请运行 .\scripts\Start-ScenarioDemo.ps1 -ConfigureAgent，输入 API Key 后启动。'
        } elseif (!$state.voiceAvailable) {
            Write-Output '文字模型配置已加载。语音转写模型尚未配置。'
        } else {
            Write-Output '文字和语音的服务端配置已加载。'
        }
    } catch {
        Write-Warning '暂时无法读取模型配置状态，请查看工作台。'
    }
}

if ($Restart -and (Test-Path -LiteralPath $pidFile)) {
    $servicePid = [int](Get-Content -LiteralPath $pidFile)
    $service = Get-CimInstance Win32_Process -Filter "ProcessId = $servicePid"
    if ($service) {
        $legacyAssembly = Join-Path $appRoot 'SunEmr.WebPreview.dll'
        $usesDemoAssembly = $service.CommandLine.Contains($runtimeAssembly) -or $service.CommandLine.Contains($legacyAssembly)
        if ($service.Name -ne 'dotnet.exe' -or !$usesDemoAssembly -or !$service.CommandLine.Contains($baseAddress)) {
            throw '记录的进程与此演示服务不符，请检查轮询端口或换一个端口。'
        }
        Stop-Process -Id $servicePid
        Wait-Process -Id $servicePid -Timeout 5 -ErrorAction SilentlyContinue
        if ($ResetTrialUsage -and (Get-Process -Id $servicePid -ErrorAction SilentlyContinue)) {
            throw '工作台服务仍在运行，暂时无法清零。'
        }
    }
}
if (Test-EditorMcp) {
    if ($ResetTrialUsage) { throw '工作台服务仍在运行，暂时无法清零。' }
    Write-EditorAddresses
    exit 0
}
if ($ResetTrialUsage) {
    $trialUsagePath = Join-Path $runtimeRoot 'agent-trial-usage.json'
    if (Test-Path -LiteralPath $trialUsagePath) {
        $backupName = 'agent-trial-usage.backup-{0:yyyyMMdd-HHmmss-fff}.json' -f (Get-Date)
        Rename-Item -LiteralPath $trialUsagePath -NewName $backupName
        Write-Output "已重置本实例的试用次数，原记录已备份为 $backupName。"
    }
}
New-Item -ItemType Directory -Path $appRoot -Force | Out-Null
Copy-Item -Path (Join-Path (Split-Path -Parent $assembly) '*') -Destination $appRoot -Recurse -Force
$server = Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList @(
    ('"' + $runtimeAssembly + '"'), '--urls', $baseAddress,
    '--contentRoot', ('"' + $runtimeRoot + '"'), '--webroot', ('"' + $webRoot + '"'), '--ChartQuill:EnableMcpDemo', 'true'
) -WorkingDirectory $workspaceRoot -WindowStyle Hidden -PassThru `
  -RedirectStandardOutput (Join-Path $runtimeRoot 'server.log') `
  -RedirectStandardError (Join-Path $runtimeRoot 'server-error.log')
$server.Id | Set-Content -LiteralPath $pidFile
for ($attempt = 0; $attempt -lt 30; $attempt++) {
    Start-Sleep -Milliseconds 200
    if ($server.HasExited) { throw "服务启动失败，请查看 $runtimeRoot/server-error.log" }
    if (Test-EditorMcp) { Write-EditorAddresses; exit 0 }
}
throw "服务尚未就绪，请查看 $runtimeRoot/server.log"
