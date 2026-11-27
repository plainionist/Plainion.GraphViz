using System.Windows;

namespace Plainion.GraphViz.Modules.Documents
{
    partial class SaveOptionsWindow : Window
    {
        public SaveOptionsWindow()
        {
            InitializeComponent();
        }

        public bool IncludeCollapsedClusters => myIncludeCollapsedClusters.IsChecked == true;

        private void OnChooseFile(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
