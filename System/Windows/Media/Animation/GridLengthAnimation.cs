using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace SistemaTienda
{
    /// <summary>
    /// WPF no trae una animación nativa para GridLength (ancho de columnas
    /// o alto de filas). Esta clase permite animar GridLengthProperty
    /// para el efecto de colapsar/expandir el sidebar del MainWindow.
    /// </summary>
    public class GridLengthAnimation : AnimationTimeline
    {
        public override Type TargetPropertyType => typeof(GridLength);

        public static readonly DependencyProperty FromProperty =
            DependencyProperty.Register("From", typeof(GridLength),
                typeof(GridLengthAnimation));
        public GridLength From
        {
            get => (GridLength)GetValue(FromProperty);
            set => SetValue(FromProperty, value);
        }

        public static readonly DependencyProperty ToProperty =
            DependencyProperty.Register("To", typeof(GridLength),
                typeof(GridLengthAnimation));
        public GridLength To
        {
            get => (GridLength)GetValue(ToProperty);
            set => SetValue(ToProperty, value);
        }

        public static readonly DependencyProperty EasingFunctionProperty =
            DependencyProperty.Register("EasingFunction", typeof(IEasingFunction),
                typeof(GridLengthAnimation));
        public IEasingFunction EasingFunction
        {
            get => (IEasingFunction)GetValue(EasingFunctionProperty);
            set => SetValue(EasingFunctionProperty, value);
        }

        protected override Freezable CreateInstanceCore() => new GridLengthAnimation();

        public override object GetCurrentValue(object defaultOriginValue,
            object defaultDestinationValue, AnimationClock animationClock)
        {
            double progress = animationClock.CurrentProgress ?? 0;

            if (EasingFunction != null)
                progress = EasingFunction.Ease(progress);

            double from = From.Value;
            double to = To.Value;
            double current = from + (to - from) * progress;

            return new GridLength(current, GridUnitType.Pixel);
        }
    }
}