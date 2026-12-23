using ImageMagick;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GifPets
{
    public class PetWindow : Window
    {
        private BitmapSource[] frames;
        private readonly System.Windows.Controls.Image image;
        private readonly DispatcherTimer timer;
        private readonly Stopwatch animationTimer;
        private int frameIndex;
        private int behavior;
        private int moveSpeed;
        private TimeSpan previousTick;
        private double animationElapsed;
        private double frameDuration;
        private bool animated;
        public string PetName { get; private set; }

        public PetWindow(string petName, BitmapSource[] frames, int fps, float scale, bool transparent, bool animated, int behavior, int moveSpeed)
        {
            if (frames is null || frames.Length == 0)
            {
                return;
            }

            PetName = petName;
            this.frames = frames;
            this.behavior = behavior;
            this.moveSpeed = moveSpeed;
            this.animated = animated;
            animationTimer = Stopwatch.StartNew();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;

            image = new System.Windows.Controls.Image
            {
                Source = frames[0],
                Width = frames[0].PixelWidth * Math.Max(0.01, scale),
                Height = frames[0].PixelHeight * Math.Max(0.01, scale),
                Stretch = Stretch.Uniform
            };

            Content = image;
            frameDuration = 1d / Math.Max(1, fps);

            timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16) // animation at 60 fps
            };
            timer.Tick += Timer_Tick;

            if ((animated && frames.Length > 1) || behavior != 0)
            {
                timer.Start();
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            DragMove();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            TimeSpan now = animationTimer.Elapsed;
            double deltaTime = Math.Clamp((now - previousTick).TotalSeconds, 0, 0.05);
            previousTick = now;

            if (animated && frames.Length > 1)
            {
                animationElapsed += deltaTime;

                while (animationElapsed >= frameDuration)
                {
                    frameIndex = (frameIndex + 1) % frames.Length; // cycle thru the frames
                    animationElapsed -= frameDuration;
                }

                image.Source = frames[frameIndex];
            }

            HandleBehavior(deltaTime);
        }

        private readonly Random rand = new();
        private Point? roamTarget;
        //private const double moveSpeed = 260;
        private bool needsToJump;
        private bool onGround;
        private double velY;
        private DateTime whenJump;
        private const double gravity = 1800;
        private const double jumpHeight = 700;
        private int jumpDirection;
        private int jumpMoveSpeed = 180;
        private int dirX = 1;
        private int dirY = 1;
        private void HandleBehavior(double deltaTime)
        {
            Rect area = SystemParameters.WorkArea;
            double maxLeft = Math.Max(area.Left, area.Right - ActualWidth);
            double maxTop = Math.Max(area.Top, area.Bottom - ActualHeight);
            double groundTop = Math.Max(area.Top, area.Bottom - ActualHeight);

            if (behavior == 3) // roam
            {
                if (double.IsNaN(Left) || double.IsNaN(Top))
                {
                    Point start = ChooseRoamTarget(area, maxLeft, maxTop);
                    Left = start.X;
                    Top = start.Y;
                }

                roamTarget ??= ChooseRoamTarget(area, maxLeft, maxTop);

                Point target = roamTarget.Value;
                double deltaX = target.X - Left;
                double deltaY = target.Y - Top;
                double distance = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
                double step = moveSpeed * deltaTime;

                if (distance <= step)
                {
                    Left = target.X;
                    Top = target.Y;
                    roamTarget = ChooseRoamTarget(area, maxLeft, maxTop);
                    return;
                }

                Left += deltaX / distance * step;
                Top += deltaY / distance * step;
            }
            else if (behavior == 2) // jump around
            {
                if (!needsToJump)
                {
                    if (double.IsNaN(Left))
                    {
                        Left = area.Left;
                    }

                    Top = groundTop;
                    onGround = true;
                    needsToJump = true;
                    whenJump = DateTime.UtcNow;
                }

                if (onGround)
                {
                    Top = groundTop;

                    if (DateTime.UtcNow < whenJump)
                    {
                        return;
                    }

                    jumpDirection = rand.Next(2) == 0 ? -1 : 1;
                    velY = -jumpHeight + (rand.NextDouble() * 20); // meow
                    onGround = false;
                }

                Left = Math.Clamp(Left + jumpDirection * jumpMoveSpeed * deltaTime, area.Left, maxLeft);

                velY += gravity * deltaTime;
                Top += velY * deltaTime;

                if (Top >= groundTop)
                {
                    Top = groundTop;
                    velY = 0;
                    onGround = true;
                    whenJump = DateTime.UtcNow.AddSeconds(0.5 + rand.NextDouble());
                }
            }
            else if (behavior == 1) // follow mouse
            {
                if (double.IsNaN(Left) || double.IsNaN(Top))
                {
                    Left = area.Left + (area.Width - ActualWidth) / 2;
                    Top = area.Top + (area.Height - ActualHeight) / 2;
                }

                System.Drawing.Point cursorPosition = System.Windows.Forms.Cursor.Position;
                Point mousePosition = PointFromScreen(new Point(cursorPosition.X, cursorPosition.Y));

                double targetLeft = Math.Clamp(Left + mousePosition.X - (ActualWidth / 2), area.Left, maxLeft);
                double targetTop = Math.Clamp(Top + mousePosition.Y - (ActualHeight / 2), area.Top, maxTop);

                double deltaX = targetLeft - Left;
                double deltaY = targetTop - Top;
                double distance = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
                double step = moveSpeed * deltaTime;

                if (distance > 0)
                {
                    double movement = Math.Min(step, distance);
                    Left += deltaX / distance * movement;
                    Top += deltaY / distance * movement;
                }
            }
            else if (behavior == 4) // dvd
            {
                if (double.IsNaN(Left) || double.IsNaN(Top))
                {
                    Left = area.Left + (area.Width - ActualWidth) / 2;
                    Top = area.Top + (area.Height - ActualHeight) / 2;
                }

                var step = moveSpeed * deltaTime;

                if (Left <= area.Left || Left >= maxLeft)
                {
                    dirX = -dirX;
                    Left = Math.Clamp(Left, area.Left, maxLeft);
                }
                if (Top <= area.Top || Top >= maxTop)
                {
                    dirY = -dirY;
                    Top = Math.Clamp(Top, area.Top, maxTop);
                }

                Left += step * dirX;
                Top += step * dirY;
            }
            else if (behavior == 5 && this == MainWindow.SelectedPet.Pet) // wasd
            {
                if (double.IsNaN(Left) || double.IsNaN(Top))
                {
                    Left = area.Width / 2;
                    Top = area.Height / 2;
                }

                var step = moveSpeed * deltaTime;

                if (Keyboard.IsKeyDown(Key.W) || Keyboard.IsKeyDown(Key.Up))
                {
                    Top = Math.Clamp(Top - step, area.Top, maxTop);
                }
                if (Keyboard.IsKeyDown(Key.S) || Keyboard.IsKeyDown(Key.Down))
                {
                    Top = Math.Clamp(Top + step, area.Top, maxTop);
                }
                if (Keyboard.IsKeyDown(Key.A) || Keyboard.IsKeyDown(Key.Left))
                {
                    Left = Math.Clamp(Left - step, area.Left, maxLeft);
                }
                if (Keyboard.IsKeyDown(Key.D) || Keyboard.IsKeyDown(Key.Right))
                {
                    Left = Math.Clamp(Left + step, area.Left, maxLeft);
                }
            }
        }

        private Point ChooseRoamTarget(Rect area, double maxLeft, double maxTop)
        {
            double x = area.Left + rand.NextDouble() * (maxLeft - area.Left);
            double y = area.Top + rand.NextDouble() * (maxTop - area.Top);

            return new Point(x, y);
        }

        protected override void OnClosed(EventArgs e)
        {
            timer.Stop();
            timer.Tick -= Timer_Tick;

            image.Source = null;
            frames = [];

            base.OnClosed(e);
        }
    }
}
