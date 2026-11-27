using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using Plainion.Graphs;
using Plainion.Graphs.Projections;
using Plainion.GraphViz.Dot;
using Plainion.GraphViz.Viewer.Abstractions.ViewModel;
using Plainion.GraphViz.Presentation;
using Plainion.Prism.Interactivity.InteractionRequest;
using Prism.Commands;

namespace Plainion.GraphViz.Modules.Documents
{
    class SaveDocumentsViewModel : ViewModelBase
    {
        public SaveDocumentsViewModel(IDomainModel model)
            : base(model)
        {
            SaveDocumentCommand = new DelegateCommand(() => SaveOptionsRequested?.Invoke(this, EventArgs.Empty), CanSave);
            SaveFileRequest = new InteractionRequest<SaveFileDialogNotification>();
        }

        public DelegateCommand SaveDocumentCommand { get; private set; }

        public event EventHandler SaveOptionsRequested;

        private bool CanSave() => Model.Presentation != null;

        public void ChooseSaveFile(bool includeCollapsedClusters)
        {
            var notification = new SaveFileDialogNotification();
            notification.RestoreDirectory = true;
            notification.Filter = "DOT files (*.dot)|*.dot|DGML files (*.dgml)|*.dgml|Plainion.GraphViz files (*.pgv)|*.pgv";
            notification.FilterIndex = 0;
            notification.DefaultExt = ".dot";

            SaveFileRequest.Raise(notification,
                n =>
                {
                    if (n.Confirmed)
                    {
                        Save(n.FileName, includeCollapsedClusters);
                    }
                });
        }

        public InteractionRequest<SaveFileDialogNotification> SaveFileRequest { get; private set; }

        private void Save(string path, bool includeCollapsedClusters)
        {
            var extension = Path.GetExtension(path);
            var isDgml = extension.Equals(".dgml", StringComparison.OrdinalIgnoreCase);
            if (!isDgml && !extension.Equals(".dot", StringComparison.OrdinalIgnoreCase))
            {
                SavePresentation(path);
                return;
            }

            var (graph, picking) = GetGraphForSave(includeCollapsedClusters);
            if (isDgml)
            {
                SaveAsDgml(path, graph, picking);
            }
            else
            {
                new DotWriter(path).Write(graph, picking, Model.Presentation);
            }
        }

        private (IGraph Graph, IGraphPicking Picking) GetGraphForSave(bool includeCollapsedClusters)
        {
            var presentation = Model.Presentation;
            var graph = presentation.TransformedGraph;
            var picking = presentation.Picking;

            if (!includeCollapsedClusters || presentation.GetModule<ITransformationModule>().Items
                .OfType<ClusterFoldingTransformation>().SingleOrDefault() is not { Clusters.Count: > 0 } folding)
            {
                return (graph, picking);
            }

            // A mask can hide the collapsed cluster itself, independently of its members.
            var hiddenClusters = graph.Clusters
                .Where(c => folding.Clusters.Contains(c.Id) && !c.Nodes.Any(picking.Pick))
                .Select(c => c.Id)
                .ToHashSet();

            var unfoldedGraph = folding.UnfoldedGraph;
            if (hiddenClusters.Count == 0)
            {
                return (unfoldedGraph, picking);
            }

            var hiddenNodes = unfoldedGraph.Clusters
                .Where(c => hiddenClusters.Contains(c.Id))
                .SelectMany(c => c.Nodes)
                .ToHashSet();
            return (unfoldedGraph, new ExpandedGraphPicking(picking, hiddenNodes));
        }

        private sealed class ExpandedGraphPicking(IGraphPicking picking, HashSet<Node> hiddenNodes) : IGraphPicking
        {
            public bool Pick(Node node) => !hiddenNodes.Contains(node) && picking.Pick(node);

            public bool Pick(Edge edge) => Pick(edge.Source) && Pick(edge.Target);

            public bool Pick(Cluster cluster) => cluster.Nodes.Any(Pick);
        }

        private void SaveAsDgml(string path, IGraph graph, IGraphPicking picking)
        {
            var captionModule = Model.Presentation.GetModule<CaptionModule>();

            using (var writer = new StreamWriter(path))
            {
                writer.WriteLine("<DirectedGraph xmlns=\"http://schemas.microsoft.com/vs/2009/dgml\">");

                writer.WriteLine("  <Nodes>");

                var visibleNodes = graph.Nodes
                    .Where(picking.Pick)
                    .ToList();

                foreach (var node in visibleNodes)
                {
                    var caption = captionModule.Get(node.Id);
                    var label = caption == null ? node.Id : (caption.Label ?? node.Id);

                    writer.WriteLine("    <Node Id=\"{0}\" Label=\"{1}\" />", SecurityElement.Escape(node.Id), SecurityElement.Escape(label));
                }
                writer.WriteLine("  </Nodes>");

                writer.WriteLine("  <Links>");

                var visibleEdges = graph.Edges
                    .Where(e => visibleNodes.Contains(e.Source) && visibleNodes.Contains(e.Target));

                foreach (var edge in visibleEdges)
                {
                    writer.WriteLine("    <Link Source=\"{0}\" Target=\"{1}\" />", SecurityElement.Escape(edge.Source.Id), SecurityElement.Escape(edge.Target.Id));
                }
                writer.WriteLine("  </Links>");

                writer.WriteLine("</DirectedGraph>");
            }
        }

        private void SavePresentation(string path)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                using (var writer = new BinaryPresentationWriter(stream))
                {
                    writer.Write(Model.Presentation);
                }
            }
        }

        protected override void OnPresentationChanged()
        {
            SaveDocumentCommand.RaiseCanExecuteChanged();
        }
    }
}
