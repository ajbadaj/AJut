namespace AJut.Core.UnitTests
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Diagnostics;
    using System.Linq;
    using AJut;
    using AJut.Tree;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [DebuggerDisplay("Tree Node - {Value} - {m_children.Count} Children")]
    public class TestTreePart
    {
        public TestTreePart Parent { get; private set; }
        public IReadOnlyList<TestTreePart> Children { get; private set; }

        List<TestTreePart> m_children = new List<TestTreePart>();


        public string Value { get; private set; }

        public TestTreePart(string value)
            : this(null, value)
        {
        }
        public TestTreePart(TestTreePart parent, string value)
        {
            this.Parent = parent;
            this.Value = value;
            this.Children = new ReadOnlyCollection<TestTreePart>(m_children);
            if (this.Parent != null)
            {
                this.Parent.m_children.Add(this);
            }
        }

        public static IEnumerable<TestTreePart> GetChildren(TestTreePart treePart)
        {
            return treePart.Children;
        }
        public static TestTreePart GetParent(TestTreePart treePart)
        {
            return treePart?.Parent;
        }

        static TestTreePart()
        {
            TreeTraversal<TestTreePart>.SetupDefaults(GetChildren, GetParent);
        }

        public override string ToString()
        {
            return "Tree Node - {0} - {1} Children".ApplyFormatArgs(this.Value, m_children.Count);
        }
    }

    public class DerivedTreePart : TestTreePart
    {
        public DerivedTreePart(string value)
            : base(value)
        { }

        public DerivedTreePart(TestTreePart parent, string value)
            : base(parent, value)
        { }
    }

    [TestClass]
    public class TreeTraversalTesting
    {
        public TestTreePart root = null;
        private TestTreePart root_a = null;
        private TestTreePart root_c = null;
        private TestTreePart a_b_c = null;
        private TestTreePart a_a = null;
        private TestTreePart a_c = null;
        private TestTreePart a_b_a = null;
        private TestTreePart a_b_b = null;
        private TestTreePart c_a_a = null;
        private TestTreePart end;
        private TestTreePart root_b;
        private TreeTraverser<TestTreePart> m_tree;

        [TestInitialize]
        public void Setup()
        {
            /*
                      root
                     /  | \
                   a    b  c
                  /|\      |
                 / | \     |
               aa ab  ac  ca
                  /|\      |\
                 / | \     | \
              aba abb abc caa cab
             * */
            root = new TestTreePart("root");
            root_a = new TestTreePart(root, "a");
            root_b = new TestTreePart(root, "b");
            root_c = new TestTreePart(root, "c");

            a_a = new DerivedTreePart(root_a, "a.a");
            var a_b = new TestTreePart(root_a, "a.b");
            a_c = new DerivedTreePart(root_a, "a.c");

            a_b_a = new DerivedTreePart(a_b, "a.b.a");
            a_b_b = new TestTreePart(a_b, "a.b.b");
            a_b_c = new TestTreePart(a_b, "a.b.c");

            var c_a = new TestTreePart(root_c, "c.a");
            c_a_a = new TestTreePart(c_a, "c.a.a");
            end = new TestTreePart(c_a, "c.a.b");

            m_tree = new TreeTraverser<TestTreePart>(root);
        }

        private static readonly string[] kBFS_Order = { "root", "a", "b", "c", "a.a", "a.b", "a.c", "c.a", "a.b.a", "a.b.b", "a.b.c", "c.a.a", "c.a.b" };
        private static readonly string[] kDFS_Order = { "root", "a", "a.a", "a.b", "a.b.a", "a.b.b", "a.b.c", "a.c", "b", "c", "c.a", "c.a.a", "c.a.b" };

        [TestMethod]
        public void TreeTraversal_CanFindChild()
        {
            var foundTreePart = TreeTraversal<TestTreePart>.GetFirstChildWhichPasses(root, node => node == a_b_c);
            Assert.AreSame(a_b_c, foundTreePart);
        }

        [TestMethod]
        public void TreeTraversal_CanFindParent()
        {
            var foundTreePart = TreeTraversal<TestTreePart>.GetFirstParentWhichPasses(a_b_c, node => node == root_a);
            Assert.AreSame(root_a, foundTreePart);
        }

        [TestMethod]
        public void TreeTraversal_CanIterateOverSeveral()
        {
            Assert.AreEqual(13, TreeTraversal<TestTreePart>.All(root).Count());
        }

        [TestMethod]
        public void TreeTraversal_BreadthFirstWorks()
        {
            int expectationIndex = 0;
            foreach (TestTreePart node in TreeTraversal<TestTreePart>.All(root, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst))
            {
                Assert.AreEqual(kBFS_Order[expectationIndex++], node.Value);
            }
        }

        [TestMethod]
        public void TreeTraversal_DepthFirstWorks()
        {
            int expectationIndex = 0;
            foreach (TestTreePart node in TreeTraversal<TestTreePart>.All(root, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst))
            {
                Assert.AreEqual(kDFS_Order[expectationIndex++], node.Value);
            }
        }

        [TestMethod]
        public void TreeTraversal_IteratorAccessor_BuiltProperly()
        {
            var treeIter = TreeTraversal<TestTreePart>.CreateIterator(root);
            while (treeIter != TreeIter<TestTreePart>.End)
            {
                if (treeIter.Node == a_b_c)
                {
                    break;
                }

                ++treeIter;
            }

            Assert.AreSame(a_b_c, treeIter.Node);
            CollectionAssert.AreEqual(treeIter.NodePath, new[] { 0, 1, 2 });

            treeIter = TreeTraversal<TestTreePart>.CreateIterator(root);
            while (treeIter != TreeIter<TestTreePart>.End)
            {
                if (treeIter.Node == c_a_a)
                {
                    break;
                }

                ++treeIter;
            }

            Assert.AreSame(c_a_a, treeIter.Node);
            CollectionAssert.AreEqual(treeIter.NodePath, new[] { 2, 0, 0 });
        }

        [TestMethod]
        public void TreeTraversal_IteratorAccessor_NodeAt_Works()
        {
            Assert.AreSame(a_b_c, TreeTraversal<TestTreePart>.NodeAt(root, new TreeNodePath(0, 1, 2)));
        }

        [TestMethod]
        public void TreeTraversal_IteratorAccessor_NodeAt_OutOfBoundsReturnsNull()
        {
            Assert.IsNull(TreeTraversal<TestTreePart>.NodeAt(root, new TreeNodePath(550, 1, 2)));
        }

        [TestMethod]
        public void TreeTraversal_IteratorAccessor_IteratorAt_OutOfBoundsReturnsEnd()
        {
            Assert.AreSame(TreeIter<TestTreePart>.End, TreeTraversal<TestTreePart>.IteratorAt(root, new TreeNodePath(550, 1, 2)));
        }

        [TestMethod]
        public void TreeTraversal_IteratorAccessor_IterateFrom_Works()
        {
            // At 0,0 we got to a->a_a, a_b_c is a child of a_b, which is a sibling to a_a - this is the hardest test of if this works or not
            TreeIter<TestTreePart> iter = TreeTraversal<TestTreePart>.IteratorAt(root, new TreeNodePath(0, 0), node => node == a_b_c);
            Assert.AreSame(a_b_c, iter.Node);
        }

        [TestMethod]
        public void TreeTraversal_ReverseIteration_BFS_Works()
        {
            var forwards = TreeTraversal<TestTreePart>.All(root, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst).Select(_ => _.Value).ToList();

            var backwards = TreeTraversal<TestTreePart>.All(root, end, eTraversalFlowDirection.ReversedThroughChildren, eTraversalStrategy.BreadthFirst).Select(_ => _.Value).ToList();


            backwards.Reverse();

            Assert.AreEqual(forwards.Count, backwards.Count);
            for (int index = 0; index < forwards.Count; ++index)
            {
                Assert.AreEqual(forwards[index], backwards[index]);
            }
        }

        // Per-level reversed sibling iteration: forward DFS through children, but at every parent
        // we iterate siblings highest-source-index-first. Orthogonal to flow direction.
        private static readonly string[] kReversedSiblingDFS_Order =
        {
            "root", "c", "c.a", "c.a.b", "c.a.a", "b", "a", "a.c", "a.b", "a.b.c", "a.b.b", "a.b.a", "a.a",
        };

        [TestMethod]
        public void TreeTraversal_SiblingOrderReversed_DFS_WalksHighestIndexFirstAtEachLevel()
        {
            var parameters = new TreeTraversalParameters<TestTreePart>(
                root,
                eTraversalFlowDirection.ThroughChildren,
                eTraversalStrategy.DepthFirst)
            {
                SiblingOrder = eSiblingOrder.Reversed,
            };

            string[] visited = TreeTraversal<TestTreePart>.All(root, parameters).Select(n => n.Value).ToArray();
            CollectionAssert.AreEqual(kReversedSiblingDFS_Order, visited);
        }

        [TestMethod]
        public void TreeTraversal_SiblingOrderForward_DefaultMatchesExistingDFS()
        {
            // Make sure passing parameters with default SiblingOrder doesn't regress the existing
            // forward-DFS sequence (kDFS_Order).
            var parameters = new TreeTraversalParameters<TestTreePart>(
                root,
                eTraversalFlowDirection.ThroughChildren,
                eTraversalStrategy.DepthFirst);

            string[] visited = TreeTraversal<TestTreePart>.All(root, parameters).Select(n => n.Value).ToArray();
            CollectionAssert.AreEqual(kDFS_Order, visited);
        }

        [TestMethod]
        public void TreeTraversal_ReverseIteration_DFS_Works()
        {
            var forwards = TreeTraversal<TestTreePart>.All(root, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst).Select(_ => _.Value).ToList();

            var backwards = TreeTraversal<TestTreePart>.All(end, eTraversalFlowDirection.ReversedThroughChildren, eTraversalStrategy.DepthFirst).Select(_ => _.Value).ToList();


            backwards.Reverse();

            Assert.AreEqual(forwards.Count, backwards.Count);
            for (int index = 0; index < forwards.Count; ++index)
            {
                Assert.AreEqual(forwards[index], backwards[index]);
            }
        }


        const int Match = 0;
        const int LeftBeforeRight = -1;
        const int RightBeforeLeft = 1;

        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_Match__BFS()
        {
            TreeNodePath left = new TreeNodePath(0, 1, 1);
            TreeNodePath right = new TreeNodePath(0, 1, 1);
            Assert.AreEqual(Match, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst));
        }
        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_Match__DFS()
        {
            TreeNodePath left = new TreeNodePath(0, 1, 1);
            TreeNodePath right = new TreeNodePath(0, 1, 1);
            Assert.AreEqual(Match, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst));
        }


        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_RightDeeperEarlyBranch__BFS()
        {
            TreeNodePath left = new TreeNodePath(0, 1);
            TreeNodePath right = new TreeNodePath(0, 0, 0);
            Assert.AreEqual(LeftBeforeRight, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst));
        }
        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_RightDeeperEarlyBranch__DFS()
        {
            TreeNodePath left = new TreeNodePath(0, 1);
            TreeNodePath right = new TreeNodePath(0, 0, 0);
            Assert.AreEqual(RightBeforeLeft, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst));
        }


        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_RightDeeperLaterBranch__BFS()
        {
            TreeNodePath left  = new TreeNodePath(0, 1, 0, 0);
            TreeNodePath right = new TreeNodePath(0, 1, 1, 0, 0);
            Assert.AreEqual(LeftBeforeRight, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst));
        }
        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_RightDeeperLaterBranch__DFS()
        {
            TreeNodePath left  = new TreeNodePath(0, 1, 0, 0);
            TreeNodePath right = new TreeNodePath(0, 1, 1, 0, 0);
            Assert.AreEqual(LeftBeforeRight, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst));
        }



        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_MatchButRightDeeper__BFS()
        {
            TreeNodePath left = new TreeNodePath(0, 1, 1);
            TreeNodePath right = new TreeNodePath(0, 1, 1, 0);
            Assert.AreEqual(LeftBeforeRight, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst));
        }
        [TestMethod]
        public void TreeTraversal_TreeCompare_Paths_MatchButRightDeeper__DFS()
        {
            TreeNodePath left = new TreeNodePath(0, 1, 1);
            TreeNodePath right = new TreeNodePath(0, 1, 1, 0);
            Assert.AreEqual(LeftBeforeRight, TreeCompare.CompareTreeNodePaths(left, right, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst));
        }

        private static readonly string[] kDerivedTreepartOrder_BFS = new string[] { "a.a", "a.c", "a.b.a" };
        private static readonly string[] kDerivedTreepartOrder_DFS = new string[] { "a.a", "a.b.a", "a.c" };

        [TestMethod]
        public void TreeTraversal_TypeTraversal_FirstChildOfType_DFS()
        {
            int resultIndex = 0;
            for(var treeIter = m_tree.IterateOverNodesOfType<DerivedTreePart>(); treeIter != TreeIter<TestTreePart>.End; ++treeIter)
            {
                Assert.AreEqual(kDerivedTreepartOrder_DFS[resultIndex++], treeIter.Node.Value);
            }
        }

        [TestMethod]
        public void TreeTraversal_TypeTraversal_FirstChildOfType_BFS()
        {
            int resultIndex = 0;
            for (var treeIter = m_tree.IterateOverNodesOfType<DerivedTreePart>(strategy:eTraversalStrategy.BreadthFirst); treeIter != TreeIter<TestTreePart>.End; ++treeIter)
            {
                Assert.AreEqual(kDerivedTreepartOrder_BFS[resultIndex++], treeIter.Node.Value);
            }
        }

        [TestMethod]
        public void TreeTraversal_ArbitraryStartPoint_BFS_Works()
        {
            /*

                     root
                     /|\
                    / | \
                   a  b  c
                  /|\     \
                 / | \     \
              aa  ab  ac    ca
                  /|\       | \
                 / | \      |  \
              aba abb abc  caa cab

             * */
            var pathTo_abb = new TreeNodePath(0, 1, 1);
            var iter = TreeTraversal<TestTreePart>.IteratorAt(root, pathTo_abb, strategy: eTraversalStrategy.BreadthFirst);
            Assert.AreNotEqual(TreeIter<TestTreePart>.End, iter);
            ++iter;
            Assert.AreNotEqual(TreeIter<TestTreePart>.End, iter);
            Assert.AreEqual(a_b_c, iter.Node);
        }

        [TestMethod]
        public void TreeTraversal_ArbitraryStartPoint_DFS_Works ()
        {
            /*
             
                    root
                     /|\
                    / | \
                   a  b  c
                  /|\     \
                 / | \     \
              aa  ab  ac    ca
                  /|\       | \
                 / | \      |  \
              aba abb abc  caa cab

             * */
            TreeNodePath pathTo_abc = new TreeNodePath(0, 1, 2);
            var iter = TreeTraversal<TestTreePart>.IteratorAt(root, pathTo_abc, strategy: eTraversalStrategy.DepthFirst, depthLimits:new LevelRestriction { AllowsExitingStartDepth = true });
            Assert.AreNotEqual(TreeIter<TestTreePart>.End, iter);
            ++iter;
            Assert.AreNotEqual(TreeIter<TestTreePart>.End, iter);
            Assert.AreEqual(a_c, iter.Node);
        }

        [TestMethod]
        public void TreeTraversal_ArbitraryStartPoint_IncludeSelfOffWorks ()
        {
            /*
             
                    root
                     /|\
                    / | \
                   a  b  c
                  /|\     \
                 / | \     \
              aa  ab  ac    ca
                  /|\       | \
                 / | \      |  \
              aba abb abc  caa cab

             * */

            var arbitraryStartPointIter = TreeTraversal<TestTreePart>.IteratorAt(root, new TreeNodePath(0,1));
            Assert.AreEqual("a.b", arbitraryStartPointIter.Node.Value);
            var found = TreeTraversal<TestTreePart>.All(arbitraryStartPointIter.Node, arbitraryStartPointIter.Node, includeSelf: false).FirstOrDefault();
            Assert.AreEqual("a.b.a", found.Value);

            var iterEnd = TreeTraversal<TestTreePart>.IteratorAt(root, new TreeNodePath(0,1,0));
            Assert.AreEqual("a.b.a", iterEnd.Node.Value);

            Assert.AreEqual(found, iterEnd.Node);
        }

        [TestMethod]
        public void TreeTraversal_FindNextSiblingOrCousin ()
        {
            /*
                      root
                     /  | \
                   a    b  c
                  /|\      |
                 / | \     |
               aa ab  ac  ca
                  /|\      |\
                 / | \     | \
              aba abb abc caa cab
            */

            // sibling
            Assert.AreEqual(a_b_c, TreeTraversal<TestTreePart>.FindNextSiblingOrCousin(a_b_b));

            // cousin
            Assert.AreEqual(a_c, TreeTraversal<TestTreePart>.FindNextSiblingOrCousin(a_b_c));

            // cousin through root
            Assert.AreEqual(root_b, TreeTraversal<TestTreePart>.FindNextSiblingOrCousin(a_c));
        }

        [TestMethod]
        public void TreeTraversal_DescendantCountWorks()
        {
            /*
                      root
                     /  | \
                   a    b  c
                  /|\      |
                 / | \     |
               aa ab  ac  ca
                  /|\      |\
                 / | \     | \
              aba abb abc caa cab
            */

            Assert.AreEqual(12, TreeTraversal<TestTreePart>.CountAllDescendants(root));
            Assert.AreEqual(0, TreeTraversal<TestTreePart>.CountAllDescendants(a_a));
            Assert.AreEqual(6, TreeTraversal<TestTreePart>.CountAllDescendants(root_a));
            Assert.AreEqual(3, TreeTraversal<TestTreePart>.CountAllDescendants(root_c));
        }

        [TestMethod]
        public void TreeTraversal_StartOfAnotherType_IsNotHandedToATypedPredicate ()
        {
            DerivedTreePart found = TreeTraversal<TestTreePart>.GetFirstChildOfType<DerivedTreePart>(root, part => part.Value == "a.a");
            Assert.AreSame(a_a, found);
        }

        [TestMethod]
        public void TreeTraversal_StartOfADerivedType_IsSkippedWhenTheTypeMustBeExact ()
        {
            var start = new DerivedTreePart("start");
            var child = new TestTreePart(start, "child");

            TestTreePart found = TreeTraversal<TestTreePart>.GetFirstChildOfType<TestTreePart>(start, _ => true, canTypeBeAncestor: false);
            Assert.AreSame(child, found);
        }

        // Depth is counted so that the root's own children are at 0
        [TestMethod]
        [DataRow(-1, 0, 0, "a, b, c")]
        [DataRow(-1, 0, 1, "a, a.a, a.b, a.c, b, c, c.a")]
        [DataRow(-1, 1, 1, "a.a, a.b, a.c, c.a")]
        [DataRow(-1, 2, -1, "a.b.a, a.b.b, a.b.c, c.a.a, c.a.b")]
        [DataRow(-1, -1, 0, "a, b, c")]
        [DataRow(1, 1, 1, "a.a, a.b, a.c, c.a")]
        [DataRow(2, -1, -1, "a.b.a, a.b.b, a.b.c, c.a.a, c.a.b")]
        public void TreeTraversal_DepthLimits_KeepOnlyTheLevelsAskedFor (int required, int min, int max, string expected)
        {
            var limits = new LevelRestriction { RequiredLevel = required, LevelSearchMin = min, LevelSearchMax = max };
            TreeIter<TestTreePart> iter = TreeTraversal<TestTreePart>.IterateOverAllNodesWhichPass(root, _ => true, strategy: eTraversalStrategy.DepthFirst, includeSelf: false, depthLimits: limits);
            Assert.AreEqual(expected, String.Join(", ", Walk(iter).Select(part => part.Value)));
        }

        [TestMethod]
        public void TreeTraversal_DepthLimits_GoingUp_PassOverTheLevelsBelow ()
        {
            TestTreePart found = TreeTraversal<TestTreePart>.GetFirstParentWhichPasses(a_b_c, _ => true, includeSelf: false, depthLimits: new LevelRestriction(0));
            Assert.AreSame(root_a, found);
        }

        [TestMethod]
        public void TreeTraversal_DepthLimits_GoingBackwards_PassOverTheLevelsBelow ()
        {
            TreeIter<TestTreePart> iter = TreeTraversal<TestTreePart>.IterateOverAllNodesWhichPass(
                root,
                end,
                _ => true,
                eTraversalFlowDirection.ReversedThroughChildren,
                eTraversalStrategy.DepthFirst,
                includeSelf: false,
                depthLimits: new LevelRestriction(0, 0)
            );
            Assert.AreEqual("c, b, a", String.Join(", ", Walk(iter).Select(part => part.Value)));
        }

        [TestMethod]
        public void TreeTraverser_CreateIterator_WithNoStart_StartsAtTheRoot ()
        {
            Assert.AreSame(root, m_tree.CreateIterator().Node);
        }

        [TestMethod]
        [DataRow(eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst)]
        [DataRow(eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.BreadthFirst)]
        [DataRow(eTraversalFlowDirection.ReversedThroughChildren, eTraversalStrategy.DepthFirst)]
        [DataRow(eTraversalFlowDirection.ReversedThroughChildren, eTraversalStrategy.BreadthFirst)]
        [DataRow(eTraversalFlowDirection.ThroughParents, eTraversalStrategy.DepthFirst)]
        public void TreeIter_NodePath_LeadsToItsNodeAtEveryStep (eTraversalFlowDirection direction, eTraversalStrategy strategy)
        {
            foreach (TestTreePart start in new[] { root, root_b, a_b_b, end })
            {
                AssertPathsLeadToTheirNodes(TreeTraversal<TestTreePart>.CreateIterator(root, start, direction, strategy));
            }
        }

        [TestMethod]
        public void TreeIter_NodePath_ChildrenThatAreNotAList_LeadsToItsNode ()
        {
            AssertPathsLeadToTheirNodes(TreeTraversal<TestTreePart>.CreateIterator(root, a_b_b, getChildrenMethodOverride: _ChildrenOneByOne));

            static IEnumerable<TestTreePart> _ChildrenOneByOne (TestTreePart part) => part.Children.Select(child => child);
        }

        [TestMethod]
        public void TreeIter_NodePath_PastTheEndOfTheStartsOwnSubTree_LeadsToItsNode ()
        {
            var parameters = new TreeTraversalParameters<TestTreePart>(root, eTraversalFlowDirection.ThroughChildren, eTraversalStrategy.DepthFirst)
            {
                DepthLimits = new LevelRestriction { AllowsExitingStartDepth = true },
            };
            AssertPathsLeadToTheirNodes(TreeTraversal<TestTreePart>.CreateIterator(a_a, parameters));
        }

        [TestMethod]
        public void TreeIter_NodePath_StartingAtAPath_LeadsToItsNode ()
        {
            AssertPathsLeadToTheirNodes(TreeTraversal<TestTreePart>.IteratorAt(root, new TreeNodePath(0, 0)));
        }

        private static IEnumerable<TestTreePart> Walk (TreeIter<TestTreePart> iter)
        {
            while (iter != TreeIter<TestTreePart>.End)
            {
                yield return iter.Node;
                ++iter;
            }
        }

        private void AssertPathsLeadToTheirNodes (TreeIter<TestTreePart> iter)
        {
            string start = iter.Node.Value;
            var wrong = new List<string>();
            while (iter != TreeIter<TestTreePart>.End)
            {
                TestTreePart ledTo = TreeTraversal<TestTreePart>.NodeAt(root, iter.NodePath);
                if (ledTo != iter.Node)
                {
                    wrong.Add($"{iter.Node.Value} has {iter.NodePath}, which is {ledTo?.Value ?? "nothing"}");
                }

                ++iter;
            }

            Assert.AreEqual("", String.Join("; ", wrong), $"Walking from {start}");
        }
    }
}
