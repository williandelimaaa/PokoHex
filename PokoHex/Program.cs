using System;
using System.IO;
using System.Windows.Forms;

namespace PokoHex;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        AppSettings.LoadTheme();
        Loc.LoadSetting();
        Theme.Start(AppSettings.DarkTheme);
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            Splash.Abort();
            Report(e.Exception);
        };
        Splash.Start();
        Splash.Report(10);
        try
        {
            Application.Run(new Main());
        }
        catch (Exception ex)
        {
            Splash.Abort();
            Report(ex);
        }
    }

    /// <summary>Shows what went wrong and saves it in PokoHex-erro.txt, next to the program, so it can be sent for a fix.</summary>
    private static void Report(Exception ex)
    {
        var text = DateTime.Now + Environment.NewLine + ex;
        try
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "PokoHex-erro.txt"), text);
        }
        catch (Exception)
        {
            // The message below is still shown.
        }
        MessageBox.Show("O PokoHex encontrou um erro.\r\n\r\n" + ex.Message
            + "\r\n\r\nOs detalhes foram salvos em PokoHex-erro.txt, na pasta do programa.", "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
