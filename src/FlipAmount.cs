using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace MooMint
{
    internal sealed class FlipAmount : Control
    {
        private const double HalfTurn = Math.PI / 2;
        private static readonly double FlipDuration = Stopwatch.Frequency * .22;

        private string text = String.Empty;
        private Digit[] digits = new Digit[0];
        private Dictionary<char, FormattedText> glyphs;
        private Typeface typeface;
        private double pixelsPerDip, digitWidth, baseline, lineHeight, digitTop, digitBottom, hinge;
        private bool rendering;

        public FlipAmount()
        {
            Focusable = false;
            IsVisibleChanged += delegate { if (!IsVisible) FinishFlips(); };
            Unloaded += delegate { FinishFlips(); };
        }

        public string Text { get { return text; } }

        public void SetValueText(string formattedAmount, bool animate)
        {
            VerifyAccess();
            string next = formattedAmount ?? String.Empty;
            bool canAnimate = animate && IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation;
            if (next == text)
            {
                if (!canAnimate) FinishFlips();
                return;
            }

            string previous = text;
            var updated = new Digit[next.Length];
            int previousIndex = canAnimate ? digits.Length - 1 : -1;
            long now = Stopwatch.GetTimestamp();
            bool moving = false;
            // Match numeric places from the right, skipping any currency or grouping marks.
            for (int i = next.Length - 1; i >= 0; i--)
            {
                char character = next[i];
                if (!Char.IsDigit(character)) continue;
                while (previousIndex >= 0 && digits[previousIndex] == null) previousIndex--;
                var digit = previousIndex >= 0 ? digits[previousIndex--] : new Digit(character);
                digit.Latest = character;
                moving |= digit.Advance(now);
                updated[i] = digit;
            }

            text = next;
            digits = updated;
            SetRendering(moving);
            if (LineWidth(previous) != LineWidth(text)) InvalidateMeasure();
            InvalidateVisual();
            var peer = UIElementAutomationPeer.FromElement(this) as AmountPeer;
            if (peer != null) peer.NotifyTextChanged(previous);
        }

        protected override Size MeasureOverride(Size constraint)
        {
            return new Size(LineWidth(text), lineHeight);
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == FontFamilyProperty || e.Property == FontSizeProperty || e.Property == FontWeightProperty ||
                e.Property == FontStyleProperty || e.Property == FontStretchProperty || e.Property == ForegroundProperty ||
                e.Property == LanguageProperty || e.Property == TextOptions.TextFormattingModeProperty)
                ResetGlyphs();
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            ResetGlyphs();
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new AmountPeer(this);
        }

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            EnsureGlyphs();
            double left = 0;
            long now = Stopwatch.GetTimestamp();
            for (int i = 0; i < text.Length; i++)
            {
                char character = text[i];
                double width = CellWidth(character);
                Digit digit = digits[i];
                if (digit == null || !digit.Moving)
                    DrawGlyph(drawing, character, left, width);
                else
                    DrawFlip(drawing, digit, left, width, digit.Progress(now));
                left += width;
            }
        }

        private void DrawFlip(DrawingContext drawing, Digit digit, double left, double width, double progress)
        {
            // The resting halves show the incoming top and the outgoing bottom. The rotating
            // half covers its side until it reaches the hinge, then the next half opens.
            if (progress < .5)
            {
                double scale = Math.Cos(progress * 2 * HalfTurn);
                double edge = hinge - (hinge - digitTop) * scale;
                DrawPart(drawing, digit.To, left, width, digitTop, edge, 1);
                DrawPart(drawing, digit.From, left, width, hinge, digitBottom, 1);
                DrawPart(drawing, digit.From, left, width, digitTop, hinge, scale);
            }
            else
            {
                double scale = Math.Sin((progress * 2 - 1) * HalfTurn);
                double edge = hinge + (digitBottom - hinge) * scale;
                DrawPart(drawing, digit.To, left, width, digitTop, hinge, 1);
                DrawPart(drawing, digit.From, left, width, edge, digitBottom, 1);
                DrawPart(drawing, digit.To, left, width, hinge, digitBottom, scale);
            }
        }

        private void DrawPart(DrawingContext drawing, char character, double left, double width,
            double top, double bottom, double scale)
        {
            if (bottom <= top || scale <= 0) return;
            if (scale < 1)
            {
                drawing.PushOpacity(.48 + .52 * scale);
                drawing.PushTransform(new ScaleTransform(1, scale, 0, hinge));
            }
            drawing.PushClip(new RectangleGeometry(new Rect(left, top, width, bottom - top)));
            DrawGlyph(drawing, character, left, width);
            drawing.Pop();
            if (scale < 1)
            {
                drawing.Pop();
                drawing.Pop();
            }
        }

        private void DrawGlyph(DrawingContext drawing, char character, double left, double width)
        {
            FormattedText glyph = Glyph(character);
            drawing.DrawText(glyph, new Point(left + (width - glyph.WidthIncludingTrailingWhitespace) / 2,
                baseline - glyph.Baseline));
        }

        private double LineWidth(string value)
        {
            EnsureGlyphs();
            double width = 0;
            foreach (char character in value) width += CellWidth(character);
            return width;
        }

        private double CellWidth(char character)
        {
            double width = Glyph(character).WidthIncludingTrailingWhitespace;
            return Char.IsDigit(character) ? Math.Max(width, digitWidth) : width;
        }

        private FormattedText Glyph(char character)
        {
            FormattedText glyph;
            if (!glyphs.TryGetValue(character, out glyph))
            {
                glyph = new FormattedText(character.ToString(), Language.GetSpecificCulture(), FlowDirection.LeftToRight,
                    typeface, FontSize, Foreground ?? Brushes.Transparent, null, TextOptions.GetTextFormattingMode(this), pixelsPerDip);
                glyphs.Add(character, glyph);
            }
            return glyph;
        }

        private void EnsureGlyphs()
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (glyphs != null && pixelsPerDip == dpi) return;
            pixelsPerDip = dpi;
            typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
            glyphs = new Dictionary<char, FormattedText>();
            digitWidth = 0;
            Rect ink = Rect.Empty;
            FormattedText sample = Glyph('0');
            baseline = sample.Baseline;
            lineHeight = sample.Height;
            for (char character = '0'; character <= '9'; character++)
            {
                FormattedText glyph = Glyph(character);
                digitWidth = Math.Max(digitWidth, glyph.WidthIncludingTrailingWhitespace);
                ink.Union(glyph.BuildGeometry(new Point(0, baseline - glyph.Baseline)).Bounds);
            }
            double edgePadding = 1 / pixelsPerDip;
            digitTop = ink.IsEmpty ? 0 : ink.Top - edgePadding;
            digitBottom = ink.IsEmpty ? lineHeight : ink.Bottom + edgePadding;
            hinge = ink.IsEmpty ? lineHeight / 2 : (ink.Top + ink.Bottom) / 2;
        }

        private void ResetGlyphs()
        {
            glyphs = null;
            InvalidateMeasure();
            InvalidateVisual();
        }

        private void SetRendering(bool active)
        {
            if (active == rendering) return;
            rendering = active;
            if (active) CompositionTarget.Rendering += RenderFrame;
            else CompositionTarget.Rendering -= RenderFrame;
        }

        private void RenderFrame(object sender, EventArgs e)
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                FinishFlips();
                return;
            }
            bool moving = false;
            long now = Stopwatch.GetTimestamp();
            foreach (Digit digit in digits)
                if (digit != null) moving |= digit.Advance(now);
            SetRendering(moving);
            InvalidateVisual();
        }

        private void FinishFlips()
        {
            if (!rendering) return;
            SetRendering(false);
            foreach (Digit digit in digits)
                if (digit != null) digit.From = digit.To = digit.Latest;
            InvalidateVisual();
        }

        private sealed class Digit
        {
            internal char From, To, Latest;
            private long started;

            internal Digit(char character) { From = To = Latest = character; }
            internal bool Moving { get { return From != To; } }

            internal bool Advance(long now)
            {
                if (Moving && now - started >= FlipDuration) From = To;
                if (!Moving && Latest != To)
                {
                    To = Latest;
                    started = now;
                }
                return Moving;
            }

            internal double Progress(long now) { return Math.Min(1, (now - started) / FlipDuration); }
        }

        private sealed class AmountPeer : FrameworkElementAutomationPeer
        {
            internal AmountPeer(FlipAmount owner) : base(owner) { }

            protected override string GetClassNameCore() { return "FlipAmount"; }

            protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Text; }

            protected override string GetNameCore() { return AccessibleText(((FlipAmount)Owner).Text); }

            internal void NotifyTextChanged(string previous)
            {
                RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, AccessibleText(previous), GetNameCore());
            }

            private string AccessibleText(string amount)
            {
                string name = base.GetNameCore();
                return String.IsNullOrEmpty(name) ? amount : name + " " + amount;
            }
        }
    }
}
