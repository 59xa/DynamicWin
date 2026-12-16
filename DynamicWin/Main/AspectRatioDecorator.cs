using System;
using System.Windows;
using System.Windows.Controls;

namespace DynamicWin.Main
{
    public sealed class AspectRatioDecorator : Decorator
    {
        public double AspectRatio { get; set; } = 16.0 / 9.0;

        protected override Size MeasureOverride(Size availableSize)
        {
            double width = availableSize.Width;
            if (double.IsInfinity(width))
            {
                Child?.Measure(availableSize);
                width = Child?.DesiredSize.Width ?? 0;
            }

            double height = width / AspectRatio;
            if (!double.IsInfinity(availableSize.Height) && height > availableSize.Height)
            {
                height = availableSize.Height;
                width = height * AspectRatio;
            }

            Child?.Measure(new Size(width, height));
            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double width = finalSize.Width;
            double height = width / AspectRatio;
            if (height > finalSize.Height)
            {
                height = finalSize.Height;
                width = height * AspectRatio;
            }

            Child?.Arrange(new Rect(0, 0, width, height));
            return finalSize;
        }
    }
}
