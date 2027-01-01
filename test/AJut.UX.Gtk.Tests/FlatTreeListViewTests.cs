namespace AJut.UX.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>The tree under a real mouse and keyboard: opening, selecting, activating and dragging rows, and what it lets go of</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class FlatTreeListViewTests
    {
        private readonly List<string> m_activated = new List<string>();
        private readonly List<string> m_doubleClicked = new List<string>();
        private ErrorLog m_errors;
        private TestWindow m_window;
        private FlatTreeListView m_tree;
        private Node m_root;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ApplyLook(isThemed: false, isDark: false, isTouch: false);
            });
            m_errors.AssertIsClean();
        }

        // ===========[ Mouse and keyboard ]===================================
        [TestMethod]
        [DataRow(false, false, false, DisplayName = "Unthemed, light")]
        [DataRow(false, true, false, DisplayName = "Unthemed, dark")]
        [DataRow(true, false, false, DisplayName = "Themed, light")]
        [DataRow(true, true, false, DisplayName = "Themed, dark")]
        [DataRow(true, true, true, DisplayName = "Themed, dark touch")]
        public void FlatTreeListView_WorkedByMouseAndKeyboardInEveryLook_OpensSelectsAndActivates (bool isThemed, bool isDark, bool isTouch)
        {
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark, isTouch));
            this.ShowTree();
            this.WaitForRows("Project", "Assets", "Code", "Docs");

            // 1. The chevron opens a row and doesn't select it
            HiddenPointer.Click(this.FindRow("Assets").Expander);
            this.WaitForRows("Project", "Assets", "Icons", "Sounds", "Code", "Docs");
            this.AssertSelected();

            // 2. A click selects
            HiddenPointer.Click(this.FindRow("Sounds"));
            this.WaitForSelected("Sounds");

            // 3. Left goes to the parent, then closes it; Right opens it, then goes to its first child
            HiddenKeyboard.Focus(this.FindRow("Sounds").GetParent());
            HiddenKeyboard.Tap("Left");
            this.WaitForSelected("Assets");
            HiddenKeyboard.Tap("Left");
            this.WaitForRows("Project", "Assets", "Code", "Docs");
            HiddenKeyboard.Tap("Right");
            this.WaitForRows("Project", "Assets", "Icons", "Sounds", "Code", "Docs");
            HiddenKeyboard.Tap("Right");
            this.WaitForSelected("Icons");

            // 4. Down goes on from there, and Return opens what is selected
            HiddenKeyboard.Tap("Down");
            this.WaitForSelected("Sounds");
            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_activated.SequenceEqual(new[] { "Sounds" }), "Return activated the selected row");
        }

        [TestMethod]
        public void FlatTreeListView_RowDoubleClicked_TogglesItThenRaisesBothEvents ()
        {
            this.ShowTree();

            HiddenPointer.MoveTo(this.FindRow("Docs"));
            HiddenDisplay.RunXDoTool("click", "--repeat", "2", "--delay", "40", "1");

            this.WaitForRows("Project", "Assets", "Code", "Docs", "Guide", "API");
            GtkTestThread.WaitUntil(() => m_activated.Count > 0, "the double click activated the row");
            CollectionAssert.AreEqual(new[] { "Docs" }, m_doubleClicked);
            CollectionAssert.AreEqual(new[] { "Docs" }, m_activated);
        }

        [TestMethod]
        public void FlatTreeListView_ContentRebuiltUnderAStillPointer_TakesTheNextClick ()
        {
            this.ShowTree(item => Gtk.CheckButton.New());
            HiddenPointer.MoveTo(this.FindRow("Assets").Content);
            HiddenDisplay.RunXDoTool("click", "1");
            GtkTestThread.WaitUntil(() => ((Gtk.CheckButton)this.FindShownRow("Assets").Content).GetActive(), "the first click arrived");

            GtkTestThread.Run(m_tree.ReloadRowContent);
            GtkTestThread.WaitUntil(() => this.FindShownRow("Assets").Content.GetWidth() > 0, "the new content is laid out");
            HiddenDisplay.RunXDoTool("click", "1");
            GtkTestThread.WaitUntil(() => ((Gtk.CheckButton)this.FindShownRow("Assets").Content).GetActive(), "the new content took the click");
        }

        [TestMethod]
        public void FlatTreeListView_ReturnHeldDown_ActivatesOnce ()
        {
            this.ShowTree();
            HiddenPointer.Click(this.FindRow("Assets"));
            this.WaitForSelected("Assets");
            HiddenKeyboard.Focus(this.FindRow("Assets").GetParent());

            // A held key repeats as more presses, which this sends by hand so that there is no waiting for the first one
            HiddenDisplay.RunXDoTool("keydown", "Return", "keydown", "Return", "keydown", "Return", "keyup", "Return");
            HiddenKeyboard.Tap("Down");
            this.WaitForSelected("Code");
            CollectionAssert.AreEqual(new[] { "Assets" }, m_activated);

            HiddenKeyboard.Tap("Return");
            GtkTestThread.WaitUntil(() => m_activated.Count == 2, "the next press activated again");
        }

        [TestMethod]
        public void FlatTreeListView_KeysTypedIntoARowsEntry_StayTheEntrys ()
        {
            this.ShowTree(_MakeEntry);
            HiddenPointer.Click(this.FindRow("Assets").Expander);
            this.WaitForRows("Project", "Assets", "Icons", "Sounds", "Code", "Docs");
            GtkTestThread.Run(() => m_tree.TrySelectItemForSource(m_root.Find("Assets")));

            Gtk.Widget entry = GtkTestThread.Run(() => this.FindShownRow("Assets").Content);
            HiddenKeyboard.Focus(entry);
            HiddenKeyboard.Tap("End");
            HiddenKeyboard.Tap("Left");
            HiddenKeyboard.Tap("x");
            HiddenKeyboard.Tap("Return");

            GtkTestThread.WaitUntil(() => ((Gtk.Entry)entry).GetText() == "Assetxs", "the entry took the keys");
            this.WaitForRows("Project", "Assets", "Icons", "Sounds", "Code", "Docs");
            Assert.IsEmpty(m_activated);

            Gtk.Widget _MakeEntry (FlatTreeItem item)
            {
                Gtk.Entry made = Gtk.Entry.New();
                made.SetText(item.Source.ToString());
                return made;
            }
        }

        // ===========[ Selection ]============================================
        [TestMethod]
        public void FlatTreeListView_Multi_EachClickTogglesARow ()
        {
            this.ShowTree(mode: eFlatTreeSelectionMode.Multi);

            HiddenPointer.Click(this.FindRow("Assets"));
            this.WaitForSelected("Assets");
            HiddenPointer.Click(this.FindRow("Docs"));
            this.WaitForSelected("Assets", "Docs");
            HiddenPointer.Click(this.FindRow("Assets"));
            this.WaitForSelected("Docs");
        }

        [TestMethod]
        public void FlatTreeListView_Extended_ClicksSelectOneControlTogglesAndShiftExtends ()
        {
            this.ShowTree(mode: eFlatTreeSelectionMode.Extended);

            HiddenPointer.Click(this.FindRow("Project"));
            this.WaitForSelected("Project");
            HiddenKeyboard.Press("ctrl");
            HiddenPointer.Click(this.FindRow("Docs"));
            HiddenKeyboard.Release("ctrl");
            this.WaitForSelected("Project", "Docs");
            HiddenPointer.Click(this.FindRow("Assets"));
            this.WaitForSelected("Assets");
            HiddenKeyboard.Press("shift");
            HiddenPointer.Click(this.FindRow("Docs"));
            HiddenKeyboard.Release("shift");
            this.WaitForSelected("Assets", "Code", "Docs");
        }

        [TestMethod]
        public void FlatTreeListView_RowThatCantBeSelected_IsNotByAClickOrFromCode ()
        {
            this.ShowTree();
            GtkTestThread.Run(() => m_tree.FindItemForSource(m_root.Find("Assets")).IsSelectable = false);

            HiddenPointer.Click(this.FindRow("Assets"));
            HiddenPointer.Click(this.FindRow("Code"));
            this.WaitForSelected("Code");
            GtkTestThread.Run(() => m_tree.TrySelectItemForSource(m_root.Find("Assets")));
            this.AssertSelected();
        }

        [TestMethod]
        public void FlatTreeListView_SelectionModeNone_SelectsNothing ()
        {
            this.ShowTree(mode: eFlatTreeSelectionMode.Extended);
            GtkTestThread.Run(() => m_tree.SetSelection(new[] { m_tree.Items[1], m_tree.Items[2] }));
            this.AssertSelected("Assets", "Code");

            GtkTestThread.Run(() => m_tree.SelectionMode = eFlatTreeSelectionMode.Single);
            this.AssertSelected("Assets");
            GtkTestThread.Run(() => m_tree.SelectionMode = eFlatTreeSelectionMode.None);
            this.AssertSelected();

            HiddenPointer.Click(this.FindRow("Code"));
            HiddenPointer.Click(this.FindRow("Docs").Expander);
            this.WaitForRows("Project", "Assets", "Code", "Docs", "Guide", "API");
            this.AssertSelected();
        }

        [TestMethod]
        public void FlatTreeListView_SelectedRowCollapsedAway_IsNotSelectedAnyMore ()
        {
            this.ShowTree();
            var changes = new List<SelectionChange<FlatTreeItem>>();
            GtkTestThread.Run(() =>
            {
                Assert.IsTrue(m_tree.TrySelectItemForSource(m_root.Find("Pages")));
                m_tree.SelectionChanged += (_, e) => changes.Add(e);
                m_tree.CollapseAll();
            });

            this.WaitForRows("Project");
            this.AssertSelected();
            Assert.HasCount(1, changes);
            Assert.IsTrue(changes[0].IsClear);
        }

        // ===========[ Dragging ]=============================================
        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void FlatTreeListView_RowDraggedUnderAnother_Moves (bool isThemed)
        {
            GtkTestThread.Run(() => ApplyLook(isThemed, isDark: true, isTouch: false));
            this.ShowTree();
            GtkTestThread.Run(() => m_tree.IsDragDropReorderEnabled = true);

            // Down past the middle of Docs, at the depth it is at
            this.Drag("Assets", "Docs", across: 0.15, down: 0.8);
            HiddenPointer.Release();

            this.WaitForRows("Project", "Code", "Docs", "Assets");
            CollectionAssert.AreEqual(new[] { "Code", "Docs", "Assets" }, m_root.Children.Select(child => child.Name).ToArray());
            this.AssertSelected();
        }

        [TestMethod]
        public void FlatTreeListView_DragOfASelectedRow_TakesTheWholeSelection ()
        {
            this.ShowTree(mode: eFlatTreeSelectionMode.Extended);
            FlatTreeReorderEventArgs asked = null;
            GtkTestThread.Run(() =>
            {
                m_tree.IsDragDropReorderEnabled = true;
                m_tree.SetSelection(new[] { m_tree.Items[1], m_tree.Items[2] });
                m_tree.DragDropReorderRequested += _TakeTheMoveOver;
            });

            this.Drag("Assets", "Docs", across: 0.15, down: 0.8);
            HiddenPointer.Release();

            GtkTestThread.WaitUntil(() => asked != null, "the move was asked for");
            CollectionAssert.AreEqual(new[] { m_root.Find("Assets"), m_root.Find("Code") }, asked.Items);
            Assert.AreSame(m_root, asked.TargetParent);
            this.WaitForRows("Project", "Assets", "Code", "Docs");
            this.AssertSelected("Assets", "Code");

            void _TakeTheMoveOver (object sender, FlatTreeReorderEventArgs e)
            {
                asked = e;
                e.Cancel = true;
            }
        }

        [TestMethod]
        public void FlatTreeListView_EscapeDuringADrag_MovesNothing ()
        {
            this.ShowTree();
            GtkTestThread.Run(() => m_tree.IsDragDropReorderEnabled = true);
            HiddenKeyboard.Focus(this.FindRow("Assets").GetParent());

            this.Drag("Assets", "Docs", across: 0.15, down: 0.8);
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => !m_tree.IsDragging, "Escape ended the drag");
            HiddenPointer.Release();

            HiddenPointer.Click(this.FindRow("Docs"));
            this.WaitForSelected("Docs");
            this.WaitForRows("Project", "Assets", "Code", "Docs");
        }

        [TestMethod]
        public void FlatTreeListView_DropTheAppRefuses_MovesNothing ()
        {
            this.ShowTree();
            GtkTestThread.Run(() =>
            {
                m_tree.IsDragDropReorderEnabled = true;
                m_tree.CanDropItem = (_, _) => false;
            });

            this.Drag("Assets", "Docs", across: 0.15, down: 0.8);
            HiddenPointer.Release();

            HiddenPointer.Click(this.FindRow("Docs"));
            this.WaitForSelected("Docs");
            this.WaitForRows("Project", "Assets", "Code", "Docs");
        }

        [TestMethod]
        public void FlatTreeListView_DragHeldAtTheBottom_ScrollsTheList ()
        {
            this.ShowTree();
            GtkTestThread.Run(() =>
            {
                m_tree.IsDragDropReorderEnabled = true;
                this.AddManyChildren();
            });

            this.Drag("Assets", m_tree, across: 0.3, down: 0.98);

            GtkTestThread.WaitUntil(() => this.IsInView("Many 30"), "the list scrolled on by itself");
            HiddenKeyboard.Focus(m_tree.ShownRows[0].GetParent());
            HiddenKeyboard.Tap("Escape");
            GtkTestThread.WaitUntil(() => !m_tree.IsDragging, "Escape ended the drag");
            HiddenPointer.Release();
        }

        // ===========[ Following its nodes ]==================================
        [TestMethod]
        public void FlatTreeListView_NodesAddedAndRemoved_RowsFollow ()
        {
            this.ShowTree();
            GtkTestThread.Run(() =>
            {
                m_tree.ExpandAll();
                m_root.Find("Assets").InsertChild(1, new Node("Fonts"));
                m_root.RemoveChild(m_root.Find("Code"));
            });

            this.WaitForRows("Project", "Assets", "Icons", "Fonts", "Sounds", "Docs", "Guide", "API");
        }

        [TestMethod]
        public void FlatTreeListView_RootItemsChangedOutOfItsWindow_ShowsThemWhenItIsBack ()
        {
            var roots = new ObservableCollection<IObservableTreeNode> { new Node("One"), new Node("Two") };
            this.ShowTree();
            GtkTestThread.Run(() => m_tree.RootItemsSource = roots);
            this.WaitForRows("One", "Two");

            GtkTestThread.Run(() => roots.Add(new Node("Three")));
            this.WaitForRows("One", "Two", "Three");

            GtkTestThread.Run(() =>
            {
                m_window.Remove(m_tree);
                roots.RemoveAt(0);
                m_window.Add(m_tree);
            });
            this.WaitForRows("Two", "Three");
        }

        [TestMethod]
        public void FlatTreeListView_OutOfItsWindowAndBack_LetsItsRowsGoAndBringsThemBackAsTheyWere ()
        {
            var content = new List<CountedContent>();
            this.ShowTree(_MakeContent);
            GtkTestThread.Run(() =>
            {
                this.AddManyChildren();
                m_tree.TrySelectItemForSource(m_root.Find("Many 300"));
            });
            GtkTestThread.WaitUntil(() => this.IsInView("Many 300"), "the selected row was scrolled to");
            Assert.IsLessThan(300, GtkTestThread.Run(() => m_tree.ShownRows.Count), "Only some of the rows have widgets");

            GtkTestThread.Run(() => m_window.Remove(m_tree));
            Assert.IsEmpty(m_tree.ShownRows);
            Assert.IsTrue(content.TrueForAll(each => each.Teardowns == 1), "Each row's content was torn down once");

            GtkTestThread.Run(() =>
            {
                m_tree.SelectionMode = eFlatTreeSelectionMode.Multi;
                m_window.Add(m_tree);
            });
            GtkTestThread.WaitUntil(() => this.IsInView("Many 300"), "the list is back where it was");
            this.AssertSelected("Many 300");

            Gtk.Widget _MakeContent (FlatTreeItem item)
            {
                CountedContent made = CountedContent.New(item.Source.ToString());
                content.Add(made);
                return made;
            }
        }

        [TestMethod]
        public void FlatTreeListView_WindowClosed_TearsItsRowsContentDown ()
        {
            var content = new List<CountedContent>();
            this.ShowTree(_MakeContent);

            GtkTestThread.Run(m_window.Dispose);

            GtkTestThread.WaitUntil(() => content.TrueForAll(each => each.Teardowns == 1), "each row's content was torn down once");
            Assert.IsEmpty(m_tree.ShownRows);

            Gtk.Widget _MakeContent (FlatTreeItem item)
            {
                CountedContent made = CountedContent.New(item.Source.ToString());
                content.Add(made);
                return made;
            }
        }

        [TestMethod]
        public void FlatTreeListView_RootHiddenAndSiblingsReversed_RowsFollow ()
        {
            this.ShowTree();

            GtkTestThread.Run(() => m_tree.IncludeRoot = false);
            this.WaitForRows("Assets", "Code", "Docs");

            GtkTestThread.Run(() =>
            {
                m_tree.StartItemsExpanded = true;
                m_tree.SiblingDisplayOrder = eSiblingOrder.Reversed;
            });
            this.WaitForRows("Docs", "API", "Guide", "Code", "Models", "UI", "Pages", "Assets", "Sounds", "Icons");
        }

        [TestMethod]
        public void FlatTreeListView_ScrolledToARowBeforeItShows_OpensThere ()
        {
            GtkTestThread.Run(() =>
            {
                m_root = MakeProject();
                this.AddManyChildren();
                m_tree = FlatTreeListView.New();
                m_tree.SetSizeRequest(400, 320);
                m_tree.Root = m_root;
                Assert.IsTrue(m_tree.TrySelectItemForSource(m_root.Find("Many 200")));
                m_window = new TestWindow(m_tree);
            });

            GtkTestThread.WaitUntil(() => this.IsInView("Many 200"), "the selected row is in view");
        }

        [TestMethod]
        public void FlatTreeListView_ReloadRowContent_BuildsTheContentAgain ()
        {
            string prefix = "Old ";
            this.ShowTree(item => Gtk.Label.New(prefix + item.Source));
            GtkTestThread.WaitUntil(() => _TextOf("Code") == "Old Code", "the first content is there");

            GtkTestThread.Run(() =>
            {
                m_tree.TrySelectItemForSource(m_root.Find("Code"));
                prefix = "New ";
                m_tree.ReloadRowContent();
            });

            Assert.AreEqual("New Code", GtkTestThread.Run(() => _TextOf("Code")));
            this.AssertSelected("Code");

            string _TextOf (string name) => ((Gtk.Label)this.FindShownRow(name)?.Content)?.GetText();
        }

        [TestMethod]
        public void FlatTreeListView_RowHeights_FollowTheContentOrTheFixedHeight ()
        {
            const int kContentHeight = 50;
            this.ShowTree(_MakeTall);
            int spacing = (int)m_tree.RowSpacing;
            GtkTestThread.WaitUntil(() => this.FindShownRow("Code")?.GetHeight() == kContentHeight + spacing, "the row is as tall as its content");

            GtkTestThread.Run(() => m_tree.FixedRowHeight = 30);
            GtkTestThread.WaitUntil(() => this.FindShownRow("Code")?.GetHeight() == 30 + spacing, "the row has the fixed height");

            Gtk.Widget _MakeTall (FlatTreeItem item)
            {
                Gtk.Label label = Gtk.Label.New(item.Source.ToString());
                label.SetSizeRequest(-1, kContentHeight);
                return label;
            }
        }

        [TestMethod]
        public void FlatTreeListView_OutOfItsWindowAndDropped_IsCollectedThoughItsNodesLiveOn ()
        {
            Node root = MakeProject();
            CollectionCheck.IsLetGo(_Make, _Use);
            GC.KeepAlive(root);

            FlatTreeListView _Make ()
            {
                FlatTreeListView tree = FlatTreeListView.New();
                tree.SetSizeRequest(300, 200);
                tree.StartItemsExpanded = true;
                tree.IsDragDropReorderEnabled = true;
                tree.Root = root;
                return tree;
            }

            void _Use (FlatTreeListView tree)
            {
                GtkTestThread.WaitUntil(() => tree.ShownRows.Count > 3, "the rows are there");
                FlatTreeRow row = GtkTestThread.Run(() => tree.ShownRows.First(each => each.Item.TreeDepth == 1));
                HiddenPointer.Click(row);
                GtkTestThread.WaitUntil(() => tree.SelectedItem != null, "the click selected");
                HiddenPointer.Click(row.Expander);
                GtkTestThread.WaitUntil(() => !row.Item.IsExpanded, "the chevron closed the row");
            }
        }

        [TestMethod]
        public void FlatTreeListView_DroppedWithTheKeyboardInARow_IsCollectedThoughItsNodesLiveOn ()
        {
            Node root = MakeProject();
            CollectionCheck.IsLetGo(_Make, _Use);
            GC.KeepAlive(root);

            FlatTreeListView _Make ()
            {
                FlatTreeListView tree = FlatTreeListView.New();
                tree.SetSizeRequest(300, 200);
                tree.StartItemsExpanded = true;
                tree.RowContentFactory = item => Gtk.Entry.New();
                tree.Root = root;
                return tree;
            }

            void _Use (FlatTreeListView tree)
            {
                GtkTestThread.WaitUntil(() => tree.ShownRows.Count > 3, "the rows are there");
                HiddenKeyboard.Focus(GtkTestThread.Run(() => tree.ShownRows.First(each => each.Item.TreeDepth == 1).Content));
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void ApplyLook (bool isThemed, bool isDark, bool isTouch)
        {
            ThemedColors.ChosenIsDark = isDark ? true : null;
            ThemedColors.UsesTouchVariant = isTouch;
            if (isThemed)
            {
                ThemedColors.LoadTheme();
            }
            else
            {
                ThemedColors.UnloadTheme();
            }
        }

        private static Node MakeProject ()
        {
            return new Node(
                "Project",
                new Node("Assets", new Node("Icons"), new Node("Sounds")),
                new Node("Code", new Node("UI", new Node("Pages")), new Node("Models")),
                new Node("Docs", new Node("Guide"), new Node("API"))
            );
        }

        /// <summary>Shows the project with its root open and everything under that closed</summary>
        private void ShowTree (Func<FlatTreeItem, Gtk.Widget> contentFactory = null, eFlatTreeSelectionMode mode = eFlatTreeSelectionMode.Single)
        {
            GtkTestThread.Run(() =>
            {
                m_root = MakeProject();
                m_tree = FlatTreeListView.New();
                m_tree.SetSizeRequest(400, 320);
                m_tree.RowContentFactory = contentFactory;
                m_tree.SelectionMode = mode;
                m_tree.ItemActivated += (_, item) => m_activated.Add(item.Source.ToString());
                m_tree.ItemDoubleClicked += (_, item) => m_doubleClicked.Add(item.Source.ToString());
                m_tree.Root = m_root;
                m_tree.Items.RootNode.IsExpanded = true;
                m_window = new TestWindow(m_tree);
            });
            this.WaitForRows("Project", "Assets", "Code", "Docs");
        }

        private void AddManyChildren ()
        {
            for (int number = 1; number <= 400; ++number)
            {
                m_root.InsertChild(m_root.Children.Count, new Node($"Many {number}"));
            }
        }

        /// <summary>Presses in one row and moves to a place on another in two steps, still holding</summary>
        private void Drag (string from, string to, double across, double down) => this.Drag(from, this.FindRow(to), across, down);

        private void Drag (string from, Gtk.Widget to, double across, double down)
        {
            HiddenPointer.MoveTo(this.FindRow(from));
            HiddenPointer.Press();
            HiddenPointer.MoveTo(to, across, down * 0.9);
            GtkTestThread.WaitUntil(() => m_tree.IsDragging, "the drag started");
            HiddenPointer.MoveTo(to, across, down);
        }

        private FlatTreeRow FindShownRow (string name) => m_tree.ShownRows.FirstOrDefault(row => row.Item?.Source.ToString() == name);

        private bool IsInView (string name)
        {
            FlatTreeRow row = this.FindShownRow(name);
            return (row != null) && row.ComputePoint(m_tree, new Graphene.Point(), out Graphene.Point place) && (place.Y >= 0.0f) && (place.Y < m_tree.GetHeight());
        }

        private FlatTreeRow FindRow (string name)
        {
            FlatTreeRow found = null;
            GtkTestThread.WaitUntil(() => (found = this.FindShownRow(name)) != null, $"{name} has a row");
            return found;
        }

        /// <summary>Waits for the rows on show, top to bottom, to be exactly these</summary>
        private void WaitForRows (params string[] names)
        {
            GtkTestThread.WaitUntil(() => _FindShown().SequenceEqual(names), $"the rows are {String.Join(", ", names)}");

            IEnumerable<string> _FindShown ()
            {
                return m_tree.ShownRows
                    .Where(row => row.GetMapped())
                    .OrderBy(row => row.ComputePoint(m_tree, new Graphene.Point(), out Graphene.Point place) ? place.Y : 0.0f)
                    .Select(row => row.Item.Source.ToString());
            }
        }

        private void WaitForSelected (params string[] names)
        {
            try
            {
                GtkTestThread.WaitUntil(() => this.FindSelected().SequenceEqual(names), "the selection");
            }
            catch (TimeoutException)
            {
                this.AssertSelected(names);
                throw;
            }
        }

        private void AssertSelected (params string[] names)
        {
            Assert.AreEqual(String.Join(", ", names), String.Join(", ", GtkTestThread.Run(this.FindSelected)), "The selected rows");
        }

        private string[] FindSelected ()
        {
            // The list and the items have to agree
            string[] selected = m_tree.SelectedItems.Select(item => item.Source.ToString()).ToArray();
            string[] marked = m_tree.Items.Where(item => item.IsSelected).Select(item => item.Source.ToString()).ToArray();
            CollectionAssert.AreEquivalent(selected, marked);
            return selected;
        }

        // ===========[ Subclasses/structs ]====================================
        private sealed class Node : ObservableTreeNode<Node>
        {
            public Node (string name, params Node[] children)
            {
                this.Name = name;
                this.CanHaveChildren = children.Length > 0;
                foreach (Node child in children)
                {
                    this.InsertChild(this.Children.Count, child);
                }
            }

            public string Name { get; }

            public override string ToString () => this.Name;

            public Node Find (string name) => (this.Name == name) ? this : this.Children.Select(child => child.Find(name)).FirstOrDefault(found => found != null);
        }
    }

    /// <summary>Row content that counts how often it is torn down</summary>
    [GObject.Subclass<CustomWidget>]
    internal partial class CountedContent : CustomWidget, IFlatTreeRowContent
    {
        public static CountedContent New (string text)
        {
            CountedContent content = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            content.Text = text;
            return content;
        }

        public string Text { get; private set; }

        public int Teardowns { get; private set; }

        public void Teardown () => ++this.Teardowns;

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 20;
            natural = 20;
        }
    }
}
