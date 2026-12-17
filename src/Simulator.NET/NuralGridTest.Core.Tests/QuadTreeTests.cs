using System.Drawing;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class QuadTreeTests
{
    [TestMethod]
    public void AddItem_OddBoundsAssignRemaindersToRightAndBottomChildren()
    {
        var tree = CreateTree(new Rectangle(10, -20, 5, 7));
        Point[] points = [new(10, -20), new(14, -14)];

        foreach (var point in points)
        {
            tree.AddItem(point);
        }

        Rectangle[] expectedBounds =
        [
            new(10, -20, 2, 3),
            new(12, -20, 3, 3),
            new(10, -17, 2, 4),
            new(12, -17, 3, 4)
        ];
        CollectionAssert.AreEqual(expectedBounds, tree.Children.Select(child => child.Bounds).ToArray());
        CollectionAssert.AreEquivalent(points, tree.GetItemsInRect(tree.Bounds).ToArray());
    }

    [TestMethod]
    [DataRow(5, 5)]
    [DataRow(5, 4)]
    [DataRow(4, 5)]
    [DataRow(4, 4)]
    [DataRow(2, 3)]
    [DataRow(3, 2)]
    public void AddItem_RecursiveSplitsPreserveEveryPointExactlyOnce(int width, int height)
    {
        var bounds = new Rectangle(-3, 7, width, height);
        var tree = CreateTree(bounds);
        var points = GetPoints(bounds);

        foreach (var point in points)
        {
            tree.AddItem(point);
        }

        Assert.AreEqual(4, tree.Children.Count);
        CollectionAssert.AreEquivalent(points, tree.GetItemsInRect(bounds).ToArray());
        foreach (var point in points)
        {
            Assert.AreEqual(1, tree.Children.Count(child => child.Bounds.Contains(point)));
            CollectionAssert.AreEqual(new[] { point }, tree.GetItemsInRect(new Rectangle(point, new Size(1, 1))).ToArray());
        }
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(1, 5)]
    [DataRow(5, 1)]
    public void AddItem_ThinBoundsRemainUnsplitAndRetainItemsBeyondCapacity(int width, int height)
    {
        var bounds = new Rectangle(2, -4, width, height);
        var tree = CreateTree(bounds);
        var points = GetPoints(bounds);

        foreach (var point in points.Concat(points))
        {
            tree.AddItem(point);
        }

        Assert.AreEqual(0, tree.Children.Count);
        CollectionAssert.AreEquivalent(points.Concat(points).ToArray(), tree.GetItemsInRect(bounds).ToArray());
    }

    [TestMethod]
    public void AddItem_ZeroDepthRetainsItemsWithoutSplitting()
    {
        var bounds = new Rectangle(0, 0, 5, 5);
        var tree = CreateTree(bounds, 0);
        var points = GetPoints(bounds);

        foreach (var point in points)
        {
            tree.AddItem(point);
        }

        Assert.AreEqual(0, tree.Children.Count);
        CollectionAssert.AreEquivalent(points, tree.GetItemsInRect(bounds).ToArray());
    }

    private static QuadTree<Point> CreateTree(Rectangle bounds, int maxDepth = 6) => new(point => point)
    {
        Bounds = bounds,
        MaxDepth = maxDepth,
        MaxItemsPerNode = 1
    };

    private static Point[] GetPoints(Rectangle bounds) =>
        (from y in Enumerable.Range(bounds.Top, bounds.Height)
         from x in Enumerable.Range(bounds.Left, bounds.Width)
         select new Point(x, y)).ToArray();
}
