using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace NuralGridTest.Core
{
    public class QuadTree<T>(Func<T, Point> getPositionCallback)
    {
        static List<T> EmptyList = new List<T>();
        public required int MaxDepth { get; init; }
        public required int MaxItemsPerNode { get; init; }
        public required Rectangle Bounds { get; init; }
        public List<QuadTree<T>> Children { get; } = new List<QuadTree<T>>();
        List<T> items = new List<T>();
        public void AddItem(T item)
        {
            if (items.Count >= MaxItemsPerNode && MaxDepth > 0 && Bounds.Width > 1 && Bounds.Height > 1)
            {
                int leftWidth = Bounds.Width / 2;
                int rightWidth = Bounds.Width - leftWidth;
                int topHeight = Bounds.Height / 2;
                int bottomHeight = Bounds.Height - topHeight;
                int midX = Bounds.Left + leftWidth;
                int midY = Bounds.Top + topHeight;

                //split grid
                Children.Add(new QuadTree<T>(getPositionCallback)
                {
                    MaxDepth = MaxDepth - 1,
                    MaxItemsPerNode = MaxItemsPerNode,
                    Bounds = new Rectangle(Bounds.Left, Bounds.Top, leftWidth, topHeight)
                });
                Children.Add(new QuadTree<T>(getPositionCallback)
                {
                    MaxDepth = MaxDepth - 1,
                    MaxItemsPerNode = MaxItemsPerNode,
                    Bounds = new Rectangle(midX, Bounds.Top, rightWidth, topHeight)
                });
                Children.Add(new QuadTree<T>(getPositionCallback)
                {
                    MaxDepth = MaxDepth - 1,
                    MaxItemsPerNode = MaxItemsPerNode,
                    Bounds = new Rectangle(Bounds.Left, midY, leftWidth, bottomHeight)
                });
                Children.Add(new QuadTree<T>(getPositionCallback)
                {
                    MaxDepth = MaxDepth - 1,
                    MaxItemsPerNode = MaxItemsPerNode,
                    Bounds = new Rectangle(midX, midY, rightWidth, bottomHeight)
                });
                //move data to children
                foreach (var value in items)
                {
                    var pos = getPositionCallback(value);
                    Children.Single(x => x.Bounds.Contains(pos)).AddItem(value);
                }

                //clear local items
                items.Clear();
            }
            if (Children.Any())//already splitted, insert to children
            {
                Children.Single(x => x.Bounds.Contains(getPositionCallback(item))).AddItem(item);
            }
            else
            {
                items.Add(item);
            }
            
        }


        public IEnumerable<T> GetItemsInRect(Rectangle rect)
        {
            if (items.Any()) //leaf node
            {
                return items.Where(x => rect.Contains(getPositionCallback(x)));
            }
            else
            {
                IEnumerable<T>? result=null;
                foreach (var child in Children)
                {
                    if (child.Bounds.IntersectsWith(rect))
                    {
                        if (result == null)
                        {
                            result = child.GetItemsInRect(rect);
                        }
                        else
                        {
                            result = result.Concat(child.GetItemsInRect(rect));
                        }
                    }
                }
                return result ?? EmptyList;
            }
        }
    }
}
