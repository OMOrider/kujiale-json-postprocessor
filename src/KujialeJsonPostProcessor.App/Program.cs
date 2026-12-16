using System.Windows.Forms;

namespace KujialeJsonPostProcessor.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 在创建任何控件前开启高 DPI 感知。
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            MessageBox.Show(
                "发生未预期错误，程序处理已停止。\r\n\r\n" + e.Exception.Message + "\r\n\r\n如果此时正在生成副本，请检查输出目录；原输入文件不会被程序修改。",
                "程序异常", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        Application.Run(new MainForm());
    }
}