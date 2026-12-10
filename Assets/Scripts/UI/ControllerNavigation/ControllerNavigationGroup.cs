using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    public enum ControllerNavigationGroupLayout
    {
        VerticalList = 0,
        HorizontalList = 1,
        Grid = 2
    }

    /// <summary>
    /// Automatically wires explicit directional navigation across dynamic or static child Selectables
    /// (vertical lists, horizontal bars, or grids), with Inspector-editable boundary escape targets.
    /// </summary>
    [DisallowMultipleComponent]
    public class ControllerNavigationGroup : MonoBehaviour
    {
        [Header("Layout")]
        [SerializeField] private ControllerNavigationGroupLayout layout = ControllerNavigationGroupLayout.VerticalList;
        [SerializeField] private bool includeNestedChildren = true;
        [SerializeField] private bool rebuildAutomatically = true;
        [SerializeField] private int explicitColumnCount;

        [Header("Wrapping")]
        [SerializeField] private bool wrapHorizontal;
        [SerializeField] private bool wrapVertical;

        [Header("Boundary Escape Targets (Optional)")]
        [SerializeField] private Selectable escapeUp;
        [SerializeField] private Selectable escapeDown;
        [SerializeField] private Selectable escapeLeft;
        [SerializeField] private Selectable escapeRight;

        private readonly List<Selectable> cachedItems = new List<Selectable>(32);
        private Func<Selectable> dynamicEscapeUp;
        private Func<Selectable> dynamicEscapeDown;
        private Func<Selectable> dynamicEscapeLeft;
        private Func<Selectable> dynamicEscapeRight;
        private bool dirty = true;

        public IReadOnlyList<Selectable> Items => cachedItems;

        public void Configure(
            ControllerNavigationGroupLayout groupLayout,
            bool wrapH = false,
            bool wrapV = false,
            int columns = 0,
            bool nested = true)
        {
            layout = groupLayout;
            wrapHorizontal = wrapH;
            wrapVertical = wrapV;
            explicitColumnCount = columns;
            includeNestedChildren = nested;
            MarkDirty();
        }

        public void SetEscapeTargets(
            Selectable up = null,
            Selectable down = null,
            Selectable left = null,
            Selectable right = null)
        {
            escapeUp = up;
            escapeDown = down;
            escapeLeft = left;
            escapeRight = right;
            MarkDirty();
        }

        public void SetDynamicEscapeProviders(
            Func<Selectable> up = null,
            Func<Selectable> down = null,
            Func<Selectable> left = null,
            Func<Selectable> right = null)
        {
            dynamicEscapeUp = up;
            dynamicEscapeDown = down;
            dynamicEscapeLeft = left;
            dynamicEscapeRight = right;
            MarkDirty();
        }

        public void MarkDirty()
        {
            dirty = true;
        }

        private void OnEnable()
        {
            dirty = true;
        }

        private void OnTransformChildrenChanged()
        {
            if (rebuildAutomatically)
            {
                dirty = true;
            }
        }

        private void LateUpdate()
        {
            if (dirty && rebuildAutomatically)
            {
                RebuildNavigation();
            }
        }

        public Selectable GetFirstInteractable()
        {
            if (dirty) RebuildNavigation();
            return cachedItems.Count > 0 ? cachedItems[0] : null;
        }

        public void RebuildNavigation()
        {
            dirty = false;
            cachedItems.Clear();

            CollectDirectOrNestedSelectables();
            int count = cachedItems.Count;
            if (count == 0) return;

            Selectable resolvedUp = ResolveEscape(dynamicEscapeUp, escapeUp);
            Selectable resolvedDown = ResolveEscape(dynamicEscapeDown, escapeDown);
            Selectable resolvedLeft = ResolveEscape(dynamicEscapeLeft, escapeLeft);
            Selectable resolvedRight = ResolveEscape(dynamicEscapeRight, escapeRight);

            switch (layout)
            {
                case ControllerNavigationGroupLayout.VerticalList:
                    WireLinear(vertical: true, resolvedUp, resolvedDown, resolvedLeft, resolvedRight);
                    break;
                case ControllerNavigationGroupLayout.HorizontalList:
                    WireLinear(vertical: false, resolvedUp, resolvedDown, resolvedLeft, resolvedRight);
                    break;
                case ControllerNavigationGroupLayout.Grid:
                    WireGrid(resolvedUp, resolvedDown, resolvedLeft, resolvedRight);
                    break;
            }
        }

        private void CollectDirectOrNestedSelectables()
        {
            if (!includeNestedChildren)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i);
                    if (!child.gameObject.activeInHierarchy) continue;
                    if (child.TryGetComponent<Selectable>(out var sel) && IsEligible(sel))
                    {
                        cachedItems.Add(sel);
                    }
                }
                return;
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (!child.gameObject.activeInHierarchy) continue;

                // Prefer the root selectable on each item container (avoids picking sub-buttons unless none on root).
                if (child.TryGetComponent<Selectable>(out var rootSel) && IsEligible(rootSel))
                {
                    cachedItems.Add(rootSel);
                    continue;
                }

                var nested = child.GetComponentsInChildren<Selectable>(false);
                for (int n = 0; n < nested.Length; n++)
                {
                    if (IsEligible(nested[n]))
                    {
                        cachedItems.Add(nested[n]);
                        break;
                    }
                }
            }
        }

        private bool IsEligible(Selectable sel)
        {
            if (sel == null || !sel.gameObject.activeInHierarchy || !sel.IsInteractable() || sel is Scrollbar)
            {
                return false;
            }

            var parentScope = GetComponentInParent<ControllerMenuScope>();
            if (parentScope != null && parentScope.IsHandledByControllerAction(sel))
            {
                return false;
            }

            return true;
        }

        private void WireLinear(bool vertical, Selectable escUp, Selectable escDown, Selectable escLeft, Selectable escRight)
        {
            int count = cachedItems.Count;
            for (int i = 0; i < count; i++)
            {
                var item = cachedItems[i];
                var nav = new Navigation { mode = Navigation.Mode.Explicit };

                if (vertical)
                {
                    nav.selectOnUp = i > 0 ? cachedItems[i - 1] : (wrapVertical && count > 1 ? cachedItems[count - 1] : escUp);
                    nav.selectOnDown = i < count - 1 ? cachedItems[i + 1] : (wrapVertical && count > 1 ? cachedItems[0] : escDown);
                    nav.selectOnLeft = escLeft;
                    nav.selectOnRight = escRight;
                }
                else
                {
                    nav.selectOnLeft = i > 0 ? cachedItems[i - 1] : (wrapHorizontal && count > 1 ? cachedItems[count - 1] : escLeft);
                    nav.selectOnRight = i < count - 1 ? cachedItems[i + 1] : (wrapHorizontal && count > 1 ? cachedItems[0] : escRight);
                    nav.selectOnUp = escUp;
                    nav.selectOnDown = escDown;
                }

                item.navigation = nav;
            }
        }

        private void WireGrid(Selectable escUp, Selectable escDown, Selectable escLeft, Selectable escRight)
        {
            int cols = ResolveGridColumns();
            if (cols <= 1)
            {
                WireLinear(vertical: true, escUp, escDown, escLeft, escRight);
                return;
            }

            int count = cachedItems.Count;
            int rows = (count + cols - 1) / cols;

            for (int i = 0; i < count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                var nav = new Navigation { mode = Navigation.Mode.Explicit };

                // Left
                if (col > 0)
                {
                    nav.selectOnLeft = cachedItems[i - 1];
                }
                else if (wrapHorizontal)
                {
                    int rowEnd = Mathf.Min(count - 1, row * cols + cols - 1);
                    nav.selectOnLeft = rowEnd != i ? cachedItems[rowEnd] : escLeft;
                }
                else
                {
                    nav.selectOnLeft = escLeft;
                }

                // Right
                if (col < cols - 1 && i + 1 < count)
                {
                    nav.selectOnRight = cachedItems[i + 1];
                }
                else if (wrapHorizontal)
                {
                    int rowStart = row * cols;
                    nav.selectOnRight = rowStart != i ? cachedItems[rowStart] : escRight;
                }
                else
                {
                    nav.selectOnRight = escRight;
                }

                // Up
                if (row > 0)
                {
                    nav.selectOnUp = cachedItems[i - cols];
                }
                else if (wrapVertical && rows > 1)
                {
                    int bottomIdx = Mathf.Min(count - 1, (rows - 1) * cols + col);
                    nav.selectOnUp = cachedItems[bottomIdx];
                }
                else
                {
                    nav.selectOnUp = escUp;
                }

                // Down
                if (i + cols < count)
                {
                    nav.selectOnDown = cachedItems[i + cols];
                }
                else if (row < rows - 1)
                {
                    // Last row is partially filled; snap down to the last item in the last row.
                    nav.selectOnDown = cachedItems[count - 1];
                }
                else if (wrapVertical && rows > 1)
                {
                    nav.selectOnDown = cachedItems[col];
                }
                else
                {
                    nav.selectOnDown = escDown;
                }

                cachedItems[i].navigation = nav;
            }
        }

        private int ResolveGridColumns()
        {
            if (explicitColumnCount > 0) return explicitColumnCount;

            if (TryGetComponent<GridLayoutGroup>(out var grid))
            {
                if (grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount && grid.constraintCount > 0)
                {
                    return grid.constraintCount;
                }

                if (grid.constraint == GridLayoutGroup.Constraint.FixedRowCount && grid.constraintCount > 0)
                {
                    return Mathf.Max(1, Mathf.CeilToInt((float)cachedItems.Count / grid.constraintCount));
                }

                var rect = transform as RectTransform;
                if (rect != null && grid.cellSize.x > 0.01f)
                {
                    float availableWidth = rect.rect.width - grid.padding.left - grid.padding.right;
                    if (availableWidth > 0f)
                    {
                        float step = grid.cellSize.x + grid.spacing.x;
                        if (step > 0.01f)
                        {
                            return Mathf.Max(1, Mathf.FloorToInt((availableWidth + grid.spacing.x + 0.5f) / step));
                        }
                    }
                }
            }

            // Fallback: count how many consecutive items share roughly the same Y position as item 0.
            if (cachedItems.Count > 1 && cachedItems[0].transform is RectTransform firstRect)
            {
                float firstY = firstRect.position.y;
                int sameRow = 1;
                for (int i = 1; i < cachedItems.Count; i++)
                {
                    if (cachedItems[i].transform is RectTransform rt && Mathf.Abs(rt.position.y - firstY) < 12f)
                    {
                        sameRow++;
                    }
                    else
                    {
                        break;
                    }
                }
                if (sameRow > 1) return sameRow;
            }

            return 1;
        }

        private Selectable ResolveEscape(Func<Selectable> provider, Selectable fallback)
        {
            if (provider != null)
            {
                var dynamicSel = provider();
                if (IsEligible(dynamicSel)) return dynamicSel;
            }

            return IsEligible(fallback) ? fallback : null;
        }
    }
}
