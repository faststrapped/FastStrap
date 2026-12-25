using System.Windows;
using System.Windows.Input;

namespace FastStrap;

public partial class SaveDialog : Window
{
    public enum Result { Save, DontSave, Cancel }

    Result _result = Result.Cancel;

    SaveDialog()
    {
        InitializeComponent();
        SaveBtn.Click += (_, _) => Done(Result.Save);
        DontBtn.Content = T("Don't save");
        DontBtn.Click += (_, _) => Done(Result.DontSave);
        CancelBtn.Click += (_, _) => Done(Result.Cancel);
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    void Done(Result r)
    {
        _result = r;
        Close();
    }

    public static Result Ask(Window owner)
    {
        var d = new SaveDialog { Owner = owner };
        d.ShowDialog();
        return d._result;
    }
}
