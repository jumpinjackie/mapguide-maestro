#region Disclaimer / License

// Copyright (C) 2011, Jackie Ng
// https://github.com/jumpinjackie/mapguide-maestro
//
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public
// License as published by the Free Software Foundation; either
// version 2.1 of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free Software
// Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301  USA
//

#endregion Disclaimer / License

using OSGeo.MapGuide.MaestroAPI;
using OSGeo.MapGuide.ObjectModels.ApplicationDefinition;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using System.Xml;

namespace Maestro.Editors.Fusion
{
    internal partial class WidgetManagementDialog : Form, INotifyResourceChanged
    {
        private IApplicationDefinition _appDef;
        private FlexibleLayoutEditorContext _context;
        private IEditorService _edsvc;

        private class WidgetItem
        {
            public string Name { get; set; }

            public string Type { get; set; }

            public string Label { get; set; }

            public bool IsDockable { get; set; }

            public IWidget Widget { get; set; }
        }

        private BindingList<WidgetItem> _items;

        public WidgetManagementDialog(IApplicationDefinition appDef, IEditorService edsvc, FlexibleLayoutEditorContext context)
        {
            InitializeComponent();
            edsvc.RegisterCustomNotifier(this);
            grdWidgets.AutoGenerateColumns = false;
            _items = new BindingList<WidgetItem>();
            _appDef = appDef;
            _context = context;
            _edsvc = edsvc;
            grdWidgets.DataSource = _items;
            grdWidgets.SelectionChanged += (s, e) => UpdateWidgetToolbarState();
            InitWidgetToolbar();
            txtMapWidgetXml.SetHighlighting("XML"); //NOXLATE
            var wset = appDef.GetFirstWidgetSet();
            SetupMapWidget(wset.MapWidget);
            foreach (var wgt in wset.Widgets)
            {
                AddWidgetItem(wgt);
            }

            this.Disposed += new EventHandler(OnDisposed);
        }

        private void InitWidgetToolbar()
        {
            btnCopy.Text = btnCopy.ToolTipText = Strings.CopyWidget;
            btnPaste.Text = btnPaste.ToolTipText = Strings.PasteWidget;
            UpdateWidgetToolbarState();
        }

        private void UpdateWidgetToolbarState()
        {
            btnCopy.Enabled = grdWidgets.SelectedRows.Count == 1;
            btnPaste.Enabled = _appDef.GetFirstWidgetSet() != null && WidgetClipboard.HasWidget();
        }

        private void btnCopy_Click(object sender, EventArgs e)
        {
            CopySelectedWidget();
        }

        private void btnPaste_Click(object sender, EventArgs e)
        {
            PasteWidget();
        }

        private void CopySelectedWidget()
        {
            if (grdWidgets.SelectedRows.Count == 1)
            {
                var item = (WidgetItem)grdWidgets.SelectedRows[0].DataBoundItem;
                if (WidgetClipboard.SetWidget(item.Widget))
                    UpdateWidgetToolbarState();
            }
        }

        private void PasteWidget()
        {
            if (_appDef.GetFirstWidgetSet() == null)
                return;

            var source = WidgetClipboard.GetWidget();
            if (source == null)
                return;

            var widget = _appDef.AddWidgetCopy(source);
            AddWidgetItem(widget);
            UpdateWidgetToolbarState();
            OnResourceChanged();
        }

        private IMapWidget _mapWidget;
        private string _initMapXml;

        private void SetupMapWidget(IMapWidget mapWidget)
        {
            _mapWidget = mapWidget;
            _initMapXml = _mapWidget.ToXml();
            txtMapWidgetXml.Text = _initMapXml;
        }

        private void OnDisposed(object sender, EventArgs e)
        {
            var handler = this.ResourceChanged;
            if (handler != null)
            {
                foreach (var h in handler.GetInvocationList())
                {
                    this.ResourceChanged -= (EventHandler)h;
                }
                this.ResourceChanged = null;
            }
        }

        private void AddWidgetItem(IWidget widget)
        {
            var item = new WidgetItem()
            {
                Name = widget.Name,
                Type = widget.Type,
                Widget = widget,
                IsDockable = true
            };

            item.IsDockable = _context.IsWidgetDockable(widget.Type);

            PropertyChangedEventHandler widgetChange = (s, e) =>
            {
                if (e.PropertyName == nameof(widget.Name))
                    item.Name = widget.Name;
            };
            widget.PropertyChanged += WeakEventHandler.Wrap(widgetChange, (eh) => widget.PropertyChanged -= eh);

            _items.Add(item);
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            var diag = new NewWidgetDialog(_appDef, _context);
            if (diag.ShowDialog() == DialogResult.OK)
            {
                var winfo = diag.SelectedWidget;
                var name = diag.WidgetName;

                var widget = _appDef.CreateWidget(name, winfo);
                _appDef.GetFirstWidgetSet().AddWidget(widget);
                AddWidgetItem(widget);
                OnResourceChanged();
            }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (grdWidgets.SelectedRows.Count == 1)
            {
                var item = (WidgetItem)grdWidgets.SelectedRows[0].DataBoundItem;
                if (MessageBox.Show(Strings.PromptDeleteWidgetAndReferences, Strings.Confirm, MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    _appDef.RemoveWidget(item.Widget.Name, true);
                    _items.Remove(item);
                    groupBox2.Controls.Clear();
                    OnResourceChanged();
                }
            }
        }

        private void grdWidgets_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                grdWidgets.Rows[e.RowIndex].Selected = true;
                btnDelete.Enabled = true;
                UpdateWidgetToolbarState();
                LoadWidgetEditor((WidgetItem)grdWidgets.Rows[e.RowIndex].DataBoundItem);
            }
        }

        private void LoadWidgetEditor(WidgetItem widgetItem)
        {
            groupBox2.Controls.Clear();
            var ed = FusionWidgetEditorMap.GetEditorForWidget(widgetItem.Widget, _context, _edsvc);
            ed.Content.Dock = DockStyle.Fill;
            groupBox2.Controls.Add(ed.Content);
        }

        private void OnResourceChanged()
        {
            this.ResourceChanged?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler ResourceChanged;

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void tabWidgets_TabIndexChanged(object sender, EventArgs e)
        {
            lblNonDockableNote.Visible = (tabWidgets.SelectedIndex == 1);
        }

        private void txtMapWidgetXml_TextChanged(object sender, EventArgs e)
        {
            btnSaveMapWidgetXml.Enabled = !(txtMapWidgetXml.Text.Equals(_initMapXml));
        }

        private void btnSaveMapWidgetXml_Click(object sender, EventArgs e)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(txtMapWidgetXml.Text);

                //Base widget properties
                XmlNode node = doc.SelectSingleNode("//WidgetType/Name"); //NOXLATE
                if (node != null)
                    _mapWidget.Name = node.InnerText;

                node = doc.SelectSingleNode("//WidgetType/Type"); //NOXLATE
                if (node != null)
                    _mapWidget.Type = node.InnerText;

                node = doc.SelectSingleNode("//WidgetType/Location"); //NOXLATE
                if (node != null)
                    _mapWidget.Location = node.InnerText;

                node = doc.SelectSingleNode("//WidgetType/MapId"); //NOXLATE
                if (node != null)
                    _mapWidget.MapId = node.InnerText;

                //Extension elements
                node = doc.SelectSingleNode("//WidgetType/Extension"); //NOXLATE
                if (node != null)
                {
                    List<XmlElement> elements = new List<XmlElement>();
                    //foreach (XmlNode child in node.ChildNodes)
                    for (int i = 0; i < node.ChildNodes.Count; i++)
                    {
                        var el = doc.CreateElement(node.ChildNodes[i].Name);
                        el.InnerXml = node.ChildNodes[i].InnerXml;
                        elements.Add(el);
                    }
                    _mapWidget.Extension.Content = elements.ToArray();
                }

                //If a UI widget, set its properties
                var uiw = _mapWidget as IUIWidget;
                if (uiw != null)
                {
                    node = doc.SelectSingleNode("//WidgetType/StatusItem"); //NOXLATE
                    if (node != null)
                        uiw.StatusText = node.InnerText;

                    node = doc.SelectSingleNode("//WidgetType/ImageUrl"); //NOXLATE
                    if (node != null)
                        uiw.ImageUrl = node.InnerText;

                    node = doc.SelectSingleNode("//WidgetType/ImageClass"); //NOXLATE
                    if (node != null)
                        uiw.ImageClass = node.InnerText;

                    node = doc.SelectSingleNode("//WidgetType/Tooltip"); //NOXLATE
                    if (node != null)
                        uiw.Tooltip = node.InnerText;

                    node = doc.SelectSingleNode("//WidgetType/Label"); //NOXLATE
                    if (node != null)
                        uiw.Label = node.InnerText;

                    node = doc.SelectSingleNode("//WidgetType/Disabled"); //NOXLATE
                    if (node != null)
                        uiw.Disabled = node.InnerText;
                }

                MessageBox.Show(Strings.WidgetUpdated);

                _initMapXml = _mapWidget.ToXml();
                txtMapWidgetXml.Text = _initMapXml;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void tabWidgets_SelectedIndexChanged(object sender, EventArgs e)
        {
            lblNonDockableNote.Visible = (tabWidgets.SelectedIndex == 1);
        }
    }
}