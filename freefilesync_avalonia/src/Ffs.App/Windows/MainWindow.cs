using System.Threading.Tasks;
using nac.Forms;
using nac.Forms.model;

namespace Ffs.App.Windows
{
    /// <summary>
    /// Phase-0 hello window: proves the published nac.Forms 12.2.2.3 package
    /// works end-to-end (menu, bound folder fields, progress, button) and
    /// establishes the shape every Ffs.App window takes (docs
    /// AGENTS_MigrationTonacForms.md section 3).  No XAML, no MVVM - fluent
    /// Nac.Forms only (section 10 agreement 1).
    /// </summary>
    public class MainWindow
    {
        public void Run()
        {
            var f = Form.NewForm();
            f.Title = "FreeFileSync (.NET)";

            f.Menu(new MenuItem[]
            {
                new MenuItem
                {
                    Header = "&File",
                    Items = new MenuItem[]
                    {
                        new MenuItem { Header = "E&xit", Action = f.Close },
                    },
                },
            });

            // Folder-pair editor: two bound directory-path fields.
            f.DirectoryPathFor("leftFolder");
            f.DirectoryPathFor("rightFolder");

            // Bound progress bar.
            f.Progress("syncProgress", 0, 100);

            // Placeholder action - Phase 1+ wires the Ffs.Core sync engine
            // here and marshals results back via Form.InvokeAsync.
            f.Button("Synchronize", () => Task.CompletedTask);

            f.Display(height: 700, width: 1000);
        }
    }
}