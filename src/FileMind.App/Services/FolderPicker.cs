using Forms = System.Windows.Forms;

namespace FileMind.App.Services;

public sealed class FolderPicker : IFolderPicker
{
    public string? PickFolder()
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "FileMind에서 관리할 루트 폴더를 선택하세요.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        return dialog.ShowDialog() == Forms.DialogResult.OK
            ? dialog.SelectedPath
            : null;
    }
}
