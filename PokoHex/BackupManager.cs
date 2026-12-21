using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using PokoHex.Core;

namespace PokoHex;

/// <summary>
/// The backups that "Save to the same folder" makes: each one is a folder named like the save, plus "-backup-" and the date,
/// next to the save folder, with the files that were replaced. Here they can be listed, compared with the save, restored and deleted.
/// </summary>
public sealed class BackupManager : Form
{
    private sealed record Backup(string Folder, DateTime? Date, string[] Files, long Size);

    private static readonly Regex StampRegex = new(@"-backup-(\d{8})-(\d{6})(-\d+)?$", RegexOptions.Compiled);

    private readonly string SaveFolderPath;
    private readonly DataGridView Grid = new();
    private readonly Label Info = new();
    private readonly Button B_Compare = new();
    private readonly Button B_Restore = new();
    private readonly Button B_Delete = new();
    private readonly Button B_Close = new();

    /// <summary>The folder that was restored into (null if nothing was restored). The main window uses it to read the save again.</summary>
    public string? RestoredInto { get; private set; }

    public BackupManager(string saveFolder)
    {
        SaveFolderPath = Path.GetFullPath(saveFolder).TrimEnd(Path.DirectorySeparatorChar);
        Text = "Backups of this save";
        Icon = Branding.WindowIcon;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(900, 480);
        MinimumSize = new Size(760, 380);
        Padding = new Padding(12);

        Info.Dock = DockStyle.Top;
        Info.Height = 64;
        Info.Text = DefaultInfo;

        Grid.Dock = DockStyle.Fill;
        Grid.AllowUserToAddRows = false;
        Grid.AllowUserToDeleteRows = false;
        Grid.AllowUserToResizeRows = false;
        Grid.ReadOnly = true;
        Grid.MultiSelect = false;
        Grid.RowHeadersVisible = false;
        Grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        Grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        Grid.BackgroundColor = SystemColors.Window;
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Date", FillWeight = 28 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Files", FillWeight = 24 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Size", FillWeight = 12 });
        Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Folder", FillWeight = 60 });
        Grid.SelectionChanged += (_, _) => UpdateButtons();

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(0, 10, 0, 0), WrapContents = false };
        B_Compare.Text = "Compare with the save";
        B_Compare.Size = new Size(210, 32);
        B_Compare.Click += (_, _) => Compare();
        B_Restore.Text = "Restore into a folder...";
        B_Restore.Size = new Size(210, 32);
        B_Restore.Click += (_, _) => Restore();
        B_Delete.Text = "Delete";
        B_Delete.Size = new Size(120, 32);
        B_Delete.Click += (_, _) => Delete();
        B_Close.Text = "Close";
        B_Close.Size = new Size(120, 32);
        B_Close.DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange([B_Compare, B_Restore, B_Delete, B_Close]);

        Controls.Add(Grid);
        Controls.Add(Info);
        Controls.Add(buttons);
        CancelButton = B_Close;
        Theme.Apply(this);
        Loc.Apply(this);
        Text = Loc.T("Backups of this save");
        Fill();
    }

    private IEnumerable<Backup> FindBackups()
    {
        var parent = Path.GetDirectoryName(SaveFolderPath);
        if (parent == null || !Directory.Exists(parent))
            yield break;
        var prefix = Path.GetFileName(SaveFolderPath) + "-backup-";
        foreach (var folder in Directory.EnumerateDirectories(parent).Where(z => Path.GetFileName(z).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            var match = StampRegex.Match(Path.GetFileName(folder));
            if (!match.Success)
                continue;
            DateTime? date = DateTime.TryParseExact(match.Groups[1].Value + match.Groups[2].Value, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
            string[] files;
            long size;
            try
            {
                var all = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToArray();
                files = [.. all.Select(z => Path.GetRelativePath(folder, z)).Order()];
                size = all.Sum(z => new FileInfo(z).Length);
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            yield return new Backup(folder, date, files, size);
        }
    }

    private void Fill()
    {
        var keep = (Grid.CurrentRow?.Tag as Backup)?.Folder;
        Grid.Rows.Clear();
        foreach (var backup in FindBackups().OrderByDescending(z => z.Date ?? DateTime.MinValue).ThenByDescending(z => z.Folder))
        {
            var files = string.Join(", ", backup.Files.Select(Path.GetFileName));
            var row = Grid.Rows[Grid.Rows.Add(backup.Date?.ToString("g", CultureInfo.CurrentCulture) ?? "?", files, FormatSize(backup.Size), Path.GetFileName(backup.Folder))];
            row.Tag = backup;
            if (backup.Folder == keep)
                Grid.CurrentCell = row.Cells[0];
        }
        if (Grid.Rows.Count == 0)
            Info.Text = Loc.T("There are no backups of this save yet. They appear here after you use “Save to the same folder”.");
        UpdateButtons();
    }

    private static string FormatSize(long bytes) => bytes >= 1024 * 1024 ? $"{bytes / 1024d / 1024d:0.#} MB" : $"{Math.Max(1, bytes / 1024)} KB";

    private Backup? Selected => Grid.CurrentRow?.Tag as Backup;

    private const string DefaultInfo = "Every time you use “Save to the same folder”, the whole save is copied to a backup folder next to the save. Choose one to compare it, restore it or delete it.";
    private const string IncompleteInfo = "This is an old backup with only the files that had changed, so the game cannot open it by itself. Use Restore and choose a new, empty folder to get a complete save.";

    private void UpdateButtons()
    {
        B_Compare.Enabled = B_Restore.Enabled = B_Delete.Enabled = Selected != null;
        if (Selected is { } backup)
            Info.Text = Loc.T(IsComplete(backup.Folder) ? DefaultInfo : IncompleteInfo);
    }

    /// <summary>A complete backup has every folder of the save (B00, G00 and S00), so the game can open it as it is.</summary>
    private bool IsComplete(string folder) => IsSaveFolder(folder)
        && Directory.EnumerateDirectories(SaveFolderPath).All(z => Directory.Exists(Path.Combine(folder, Path.GetFileName(z))));

    private static string Describe(string path)
    {
        try
        {
            var save = SaveFile.Read(File.ReadAllBytes(path));
            var hours = save.PlaySeconds is double seconds ? $"{(int)(seconds / 3600)}h {(int)(seconds % 3600 / 60):00}min" : "?";
            return $"{save.PlayerName}, {hours}";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            return Loc.T("could not be read");
        }
    }

    private void Compare()
    {
        if (Selected is not { } backup)
            return;
        var lines = new List<string> { Loc.F("Backup of {0} compared with the save as it is now:", backup.Date?.ToString("g", CultureInfo.CurrentCulture) ?? "?"), string.Empty };
        foreach (var relative in backup.Files)
        {
            var old = Path.Combine(backup.Folder, relative);
            var now = Path.Combine(SaveFolderPath, relative);
            var name = Path.GetFileName(relative);
            if (!File.Exists(now))
            {
                lines.Add(Loc.F("{0}: the save has no such file now.", name));
                continue;
            }
            byte[] a, b;
            try { a = File.ReadAllBytes(old); b = File.ReadAllBytes(now); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { lines.Add(Loc.F("{0}: could not be read.", name)); continue; }
            if (a.AsSpan().SequenceEqual(b))
            {
                lines.Add(Loc.F("{0}: identical.", name));
                continue;
            }
            var different = a.Length != b.Length ? Math.Abs(a.Length - b.Length) : Enumerable.Range(0, a.Length).Count(i => a[i] != b[i]);
            lines.Add(Loc.F("{0}: {1} bytes are different.", name, different.ToString("N0", CultureInfo.CurrentCulture)));
            if (string.Equals(name, "CMNDAT.BIN", StringComparison.OrdinalIgnoreCase))
                lines.Add("      " + Loc.F("Backup: {0}   |   Save now: {1}", Describe(old), Describe(now)));
        }
        MessageBox.Show(this, string.Join("\r\n", lines), Loc.T("Compare with the save"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static bool IsSaveFolder(string folder) =>
        File.Exists(Path.Combine(folder, "G00", "CMNDAT.BIN")) && Directory.Exists(Path.Combine(folder, "S00"));

    private static string NewBackupName(string folder)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var name = folder + "-backup-" + stamp;
        for (var n = 2; Directory.Exists(name); n++)
            name = folder + "-backup-" + stamp + "-" + n;
        return name;
    }

    private static void CopyAll(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }

    /// <summary>
    /// Puts the files of the backup into a folder the person chooses. A save folder gets its files replaced (after a safety copy of the files
    /// that are replaced); an empty folder gets a complete copy of the save with the backup files on top.
    /// </summary>
    private void Restore()
    {
        if (Selected is not { } backup)
            return;
        using var dialog = new FolderBrowserDialog
        {
            Description = Loc.T("Choose the save folder to restore into (its files are copied first to a safety backup), or a new, empty folder to get a restored copy."),
            SelectedPath = SaveFolderPath,
            UseDescriptionForTitle = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        var target = Path.GetFullPath(dialog.SelectedPath).TrimEnd(Path.DirectorySeparatorChar);
        var date = backup.Date?.ToString("g", CultureInfo.CurrentCulture) ?? "?";
        try
        {
            if (IsSaveFolder(target))
            {
                var same = target.Equals(SaveFolderPath, StringComparison.OrdinalIgnoreCase);
                var text = Loc.F("Restore the backup of {0} into this folder?\r\n{1}\r\n\r\nThe whole save is copied first to a new safety backup folder.", date, target)
                    + (same ? "\r\n\r\n" + Loc.T("Changes in PokoHex that were not exported yet will be lost, because the save is read again.") : string.Empty);
                if (MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                var safety = NewBackupName(target);
                SaveFolder.CopyWholeSave(target, safety); // the whole save as it is now, so this safety copy is complete too
                CopyInto(backup, target);
                RestoredInto = target;
                Fill();
                MessageBox.Show(this, Loc.F("The backup was restored.\r\n\r\nThe save as it was before is kept in:\r\n{0}", safety), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (!File.Exists(target) && (!Directory.Exists(target) || !Directory.EnumerateFileSystemEntries(target).Any()))
            {
                if (target.StartsWith(SaveFolderPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose a folder outside the opened save.");
                if (MessageBox.Show(this, Loc.F("Make a restored copy of the save in this empty folder?\r\n{0}\r\n\r\nIt gets a full copy of the save as it is now, with the files of the backup of {1} on top.", target, date),
                        "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                Directory.CreateDirectory(target);
                CopyAll(SaveFolderPath, target);
                CopyInto(backup, target);
                MessageBox.Show(this, Loc.F("The restored copy is ready in:\r\n{0}", target), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, Loc.T("That folder is not a save folder and it is not empty. Choose a save folder or an empty folder."), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Loc.Msg(ex.Message), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void CopyInto(Backup backup, string target)
    {
        foreach (var relative in backup.Files)
        {
            var destination = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var temp = destination + ".pokohex-tmp";
            File.Copy(Path.Combine(backup.Folder, relative), temp, true);
            File.Move(temp, destination, true);
        }
    }

    private void Delete()
    {
        if (Selected is not { } backup)
            return;
        // Only folders that this program names as backups are ever deleted.
        if (!StampRegex.IsMatch(Path.GetFileName(backup.Folder)))
            return;
        var text = Loc.F("Delete this backup for good?\r\n{0}\r\n\r\nIt does not go to the Recycle Bin, so it cannot be undone.", backup.Folder);
        if (MessageBox.Show(this, text, "PokoHex", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        try
        {
            Directory.Delete(backup.Folder, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Loc.Msg(ex.Message), "PokoHex", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        Fill();
    }
}
