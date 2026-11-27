using System;
using System.Windows;
using System.Windows.Controls;
using Prism.Navigation.Regions;

namespace Plainion.GraphViz.Modules.Documents
{
    [ViewSortHint(Viewer.Abstractions.RegionNames.PrimaryToolBox + ".0020")]
    partial class SaveDocumentsView : UserControl
    {
        private readonly SaveDocumentsViewModel myModel;

        public SaveDocumentsView(SaveDocumentsViewModel model)
        {
            InitializeComponent();

            myModel = model;
            myModel.SaveOptionsRequested += OnSaveOptionsRequested;
            DataContext = myModel;
        }

        private void OnSaveOptionsRequested(object sender, EventArgs e)
        {
            var dialog = new SaveOptionsWindow { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                myModel.ChooseSaveFile(dialog.IncludeCollapsedClusters);
            }
        }
    }
}
