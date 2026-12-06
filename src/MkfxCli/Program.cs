using System.Reflection;
using MakoKaraGenerator.Core.Projects;
using MakoKaraGenerator.MkfxCli.Cli;
using MakoKaraGenerator.MkfxCli.Commands;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    PrintRootHelp();
    return ExitCodes.Success;
}

if (args[0] is "-v" or "--version" or "version")
{
    string cliVer = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
    Console.WriteLine($"mkfx {cliVer} (MakoKaraGenerator Engine {ProductVersion.Current}, SDK 2.0.x)");
    return ExitCodes.Success;
}

string command = args[0].ToLowerInvariant();
string[] subArgs = args[1..];

try
{
    return command switch
    {
        "doctor" => await DoctorCommand.RunAsync(subArgs, cts.Token).ConfigureAwait(false),
        "init" => InitCommand.Run(subArgs),
        "refresh" => RefreshCommand.Run(subArgs),
        "check" => await CheckCommand.RunAsync(subArgs, cts.Token).ConfigureAwait(false),
        "pack" => await PackCommand.RunAsync(subArgs, cts.Token).ConfigureAwait(false),
        "inspect" => await InspectCommand.RunAsync(subArgs, cts.Token).ConfigureAwait(false),
        "verify" => await VerifyCommand.RunAsync(subArgs, cts.Token).ConfigureAwait(false),
        "preview" => await PreviewCommand.RunAsync(subArgs, cts.Token).ConfigureAwait(false),
        _ => throw new CliUsageException($"未知子命令：{args[0]}。运行 mkfx --help 查看可用命令。"),
    };
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("操作已取消。");
    return ExitCodes.Cancelled;
}
catch (CliUsageException ex)
{
    Console.Error.WriteLine("参数错误：" + ex.Message);
    return ExitCodes.UsageError;
}
catch (CliEnvironmentException ex)
{
    Console.Error.WriteLine("环境错误：" + ex.Message);
    return ExitCodes.EnvironmentError;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"执行失败 ({ex.GetType().Name})：{ex.Message}");
    return ExitCodes.ValidationFailed;
}

static void PrintRootHelp()
{
    Console.WriteLine($"""
        mkfx — MakoKaraGenerator SDK v2 (.mkfx) 独立无头开发、验收、预览与打包工具链
        引擎版本：{ProductVersion.Current} | 合同：packageVersion=3 / sdkVersion=2.0.x

        用法：
          mkfx <command> [options]

        子命令：
          doctor     检查本机 Vulkan/CPU 后端、脚本 SDK 参考集、内嵌字体与 FFmpeg
          init       生成合规 SDK v2 效果包骨架（controller / visual / graph / material / hybrid）
          refresh    刷新 manifest.json 中的 files[].sha256 并规范化格式
          check      静态闭包/合同校验（加 --compile 执行 Roslyn 纯度与资源准入编译）
          verify     真机 Vulkan/CPU 渲染验证、像素变化断言、关键帧拼图与 --workshop 720 帧准入
          preview    渲染连续动画预览视频（webm/mp4）与静态封面（cover.webp）
          pack       准入校验并确定性导出 .mkfx 归档（含往返重读校验）
          inspect    查看包目录或 .mkfx 归档的结构化元数据（--json 可供市场索引复用）

        全局选项：
          --json     将结果以 JSON 格式输出到 stdout（进度走 stderr）
          -q,--quiet 静默常规日志
          -h,--help  查看帮助（可配合子命令，如 mkfx verify --help）
          --version  查看版本信息
        """);
}
