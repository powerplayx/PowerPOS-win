using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PowerPosWin
{
    /// <summary>Scrollable, responsive grid of product cards.</summary>
    public sealed class ProductGrid : ScrollableControl
    {
        private readonly List<ProductCard> _cards = new List<ProductCard>();
        public int Gap = 14;
        public int CardHeight = 262;
        public int MinCardWidth = 196;
        public event EventHandler AddRequested;
        public event EventHandler BarcodeRequested;
        public event EventHandler EditRequested;

        public ProductGrid()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            AutoScroll = true;
        }

        public IList<ProductCard> Cards { get { return _cards; } }

        public void SetCards(List<ProductCard> cards)
        {
            SuspendLayout();
            foreach (ProductCard old in _cards)
            {
                Controls.Remove(old);
                old.Dispose();
            }
            _cards.Clear();
            foreach (ProductCard card in cards)
            {
                card.AddRequested += delegate(object sender, EventArgs e) { if (AddRequested != null) AddRequested(sender, e); };
                card.BarcodeRequested += delegate(object sender, EventArgs e) { if (BarcodeRequested != null) BarcodeRequested(sender, e); };
                card.EditRequested += delegate(object sender, EventArgs e) { if (EditRequested != null) EditRequested(sender, e); };
                _cards.Add(card);
                Controls.Add(card);
            }
            ResumeLayout();
            Relayout();
        }

        public void Relayout()
        {
            if (Width <= 0) return;
            List<ProductCard> visible = new List<ProductCard>();
            foreach (ProductCard card in _cards)
            {
                if (card.Visible) visible.Add(card);
            }
            int usable = Math.Max(MinCardWidth, Width - (AutoScroll ? SystemInformation.VerticalScrollBarWidth : 0));
            int columns = Math.Max(1, (usable + Gap) / (MinCardWidth + Gap));
            int cardWidth = (usable - (columns - 1) * Gap) / columns;
            if (cardWidth < MinCardWidth) cardWidth = MinCardWidth;
            int row = 0;
            int column = 0;
            foreach (ProductCard card in visible)
            {
                card.SetBounds(column * (cardWidth + Gap), row * (CardHeight + Gap), cardWidth, CardHeight);
                column++;
                if (column >= columns)
                {
                    column = 0;
                    row++;
                }
            }
            if (column > 0) row++;
            int contentHeight = Math.Max(0, row * (CardHeight + Gap) - Gap);
            AutoScrollMinSize = new Size(0, contentHeight);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Relayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Bg);
            base.OnPaint(e);
        }
    }
}
