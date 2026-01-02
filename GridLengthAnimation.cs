using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace SKYEmulator
{
    /// <summary>
    /// Animazione personalizzata per GridLength (per animare Height/Width delle righe/colonne)
    /// </summary>
    public class GridLengthAnimation : AnimationTimeline
    {
        public static readonly DependencyProperty ToProperty =
            DependencyProperty.Register("To", typeof(GridLength?), typeof(GridLengthAnimation));

        public static readonly DependencyProperty FromProperty =
            DependencyProperty.Register("From", typeof(GridLength?), typeof(GridLengthAnimation));

        public static readonly DependencyProperty EasingFunctionProperty =
            DependencyProperty.Register("EasingFunction", typeof(IEasingFunction), typeof(GridLengthAnimation));

        public GridLength? To
        {
            get { return (GridLength?)GetValue(ToProperty); }
            set { SetValue(ToProperty, value); }
        }

        public GridLength? From
        {
            get { return (GridLength?)GetValue(FromProperty); }
            set { SetValue(FromProperty, value); }
        }

        public IEasingFunction? EasingFunction
        {
            get { return (IEasingFunction?)GetValue(EasingFunctionProperty); }
            set { SetValue(EasingFunctionProperty, value); }
        }

        public override Type TargetPropertyType => typeof(GridLength);

        protected override Freezable CreateInstanceCore()
        {
            return new GridLengthAnimation();
        }

        public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
        {
            if (animationClock.CurrentProgress == null)
                return defaultOriginValue;

            var progress = animationClock.CurrentProgress.Value;
            var from = From ?? (GridLength)defaultOriginValue;
            var to = To ?? (GridLength)defaultDestinationValue;

            // Supporta solo GridLength con valori assoluti (pixel)
            if (from.GridUnitType != GridUnitType.Pixel || to.GridUnitType != GridUnitType.Pixel)
            {
                // Fallback per altri tipi
                return progress < 0.5 ? from : to;
            }

            // Interpola linearmente tra i valori
            var currentValue = from.Value + (to.Value - from.Value) * progress;
            
            // Applica easing se presente
            if (EasingFunction != null)
            {
                var easedProgress = EasingFunction.Ease(progress);
                currentValue = from.Value + (to.Value - from.Value) * easedProgress;
            }

            return new GridLength(Math.Max(0, currentValue), GridUnitType.Pixel);
        }
    }
}
