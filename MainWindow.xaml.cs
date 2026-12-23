using ImageMagick;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace GifPets
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            if (!Directory.Exists("Pets")) Directory.CreateDirectory("Pets");
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            PetsCombobox.ItemsSource = pets;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            DragMove();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (PetListItem item in pets.ToArray())
            {
                item.Pet.Close();
            }

            Close();
        }

        private int fps = 30;
        private float scale = 0.5f;
        private bool transparent = false;
        private bool animated = true;
        private int behavior = 0;
        private int moveSpeed = 280;

        private bool failed = false;
        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.SaveFileDialog dialog = new();
            dialog.InitialDirectory = Path.GetFullPath("Pets");
            dialog.Filter = "Text files (*.txt)|*.txt";

            if (GifImage.Source is not BitmapSource bitmap)
            {
                MessageBox.Show(this, "Load a GIF before saving.");
                return;
            }

            if (dialog.ShowDialog().Value)
            {
                FileLabel.Content = "Pet: " + dialog.SafeFileName.Split(".txt")[0];

                try
                {
                    PngBitmapEncoder encoder = new();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));

                    using FileStream stream = File.Create(dialog.FileName);
                    encoder.Save(stream);
                }
                catch
                {
                    MessageBox.Show(this, "Unable to save pet.");
                    File.Delete(dialog.FileName);
                    failed = true;
                }

                if (!failed)
                {
                    File.AppendAllText(dialog.FileName, $"\nsettings:\n{fps}\n{scale}\n{transparent}\n{animated}\n{behavior}\n{gifFrames.Length}\n{moveSpeed}");

                    FileLabel.Content = "Pet: " + Path.GetFileNameWithoutExtension(dialog.FileName);
                    MessageBox.Show(this, "Pet saved.");
                }

                failed = false;
            }
        }

        private string[] settings;
        private async void LoadButton_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new();
            dialog.InitialDirectory = Path.GetFullPath("Pets");
            dialog.Filter = "Text files (*.txt)|*.txt";

            if (dialog.ShowDialog().Value)
            {
                try
                {
                    settings = File.ReadAllLines(dialog.FileName)[^7..];
                    int savedFrameCount = int.Parse(settings[5]);

                    var loaded = await Task.Run(() => LoadGif(dialog.FileName, true));
                    GifImage.Source = loaded.FlatSheet;
                    gifFrames = SplitSheet(loaded.FlatSheet, savedFrameCount);
                }
                catch
                {
                    MessageBox.Show(this, "Unable to load pet.");
                    failed = true;
                }

                if (!failed)
                {
                    try
                    {
                        settings = File.ReadAllLines(dialog.FileName)[^7..]; // get the lines past the divider
                        fps = int.Parse(settings[0]);
                        scale = float.Parse(settings[1]);
                        transparent = bool.Parse(settings[2]);
                        animated = bool.Parse(settings[3]);
                        behavior = int.Parse(settings[4]);
                        moveSpeed = int.Parse(settings[6]);

                        FpsTextbox.Text = fps.ToString();
                        ScaleTextbox.Text = scale.ToString();
                        TransparentCheckbox.IsChecked = transparent;
                        AnimatedCheckbox.IsChecked = animated;
                        MovementCombobox.SelectedIndex = behavior;
                        SpeedTextbox.Text = moveSpeed.ToString();

                        FileLabel.Content = "Pet: " + Path.GetFileNameWithoutExtension(dialog.FileName);
                        FrameLabel.Content = $"{gifFrames.Length} frames";
                        MessageBox.Show(this, "Pet loaded.");
                    }
                    catch
                    {
                        MessageBox.Show(this, "Unable to load pet settings.");
                        failed = true;
                    }
                }

                failed = false;
            }
        }

        private static (BitmapImage FlatSheet, BitmapImage[] Frames) LoadGif(string filePath, bool isPetFile)
        {
            byte[] fileBytes = File.ReadAllBytes(filePath);
            int offset;

            if (isPetFile)
            {
                offset = fileBytes.AsSpan().IndexOf("\nsettings:\n"u8); // ignore settings from being read

                if (offset < 0)
                {
                    return (null, null);
                }
            }
            else
            {
                offset = fileBytes.Length; // read the whole file
            }

            using MemoryStream imageStream = new(fileBytes, 0, offset, writable: false);
            using MagickImageCollection images = [];

            images.Read(imageStream);
            images.Coalesce();

            byte[] sheetBytes;
            using (var sheet = images.AppendHorizontally())
            {
                sheetBytes = sheet.ToByteArray(MagickFormat.Png);
            }

            BitmapImage[] frames = images.Select(img => ToBitmapImage(img.ToByteArray(MagickFormat.Png))).ToArray();
            return (ToBitmapImage(sheetBytes), frames);
        }

        private static BitmapImage ToBitmapImage(byte[] pngBytes)
        {
            // fuckass bitmapimage converter

            using MemoryStream stream = new(pngBytes);

            BitmapImage bitmap = new();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();

            return bitmap;
        }

        private BitmapSource[] gifFrames = [];
        private static BitmapSource[] SplitSheet(BitmapImage sheet, int frameCount)
        {
            if (frameCount <= 0 || sheet.PixelWidth % frameCount != 0)
            {
                return null;
            }

            int frameWidth = sheet.PixelWidth / frameCount;
            BitmapSource[] frames = new BitmapSource[frameCount];

            for (int i = 0; i < frameCount; i++)
            {
                CroppedBitmap frame = new(sheet, new Int32Rect(i * frameWidth, 0, frameWidth, sheet.PixelHeight));

                frame.Freeze();
                frames[i] = frame;
            }

            return frames;
        }

        private async void AddButton_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new();
            dialog.Filter = "Gif files (*.gif)|*.gif";

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                GifImage.Source = null;
                var loaded = await Task.Run(() => LoadGif(dialog.FileName, false));
                GifImage.Source = loaded.FlatSheet;
                gifFrames = loaded.Frames;
                FrameLabel.Content = $"{gifFrames.Length} frames";
            }
            catch
            {
                MessageBox.Show(this, "Unable to load GIF.");
            }
        }

        private readonly ObservableCollection<PetListItem> pets = []; // notifies when a new pet is added or removed
        private int nextPetNumber;
        public static PetListItem SelectedPet;
        private void ShowButton_Click(object sender, RoutedEventArgs e)
        {
            if (gifFrames.Length == 0)
            {
                MessageBox.Show(this, "Load a GIF before spawning.");
                return;
            }

            string petName = $"{FileLabel.Content} {++nextPetNumber}";

            BitmapSource[] finalFrames = transparent ? gifFrames.Select(frame => RemoveBG(frame)).ToArray() : gifFrames;

            PetWindow pet = new(petName, finalFrames, fps, scale, transparent, animated, behavior, moveSpeed)
            {
                //Owner = this
            };

            PetListItem item = new(petName, pet);
            pet.Closed += PetWindow_Closed;

            pets.Add(item);
            PetsCombobox.SelectedItem = item;
            pet.Show();
            UpdateGuh();
        }

        private void UpdateGuh()
        {
            if (pets.Count > 0)
            {
                KillAllButton.IsEnabled = true;
            }
            else
            {
                KillAllButton.IsEnabled = false;
            }
        }

        // mostly found online i couldn't bother to make it myself :3
        private static BitmapSource RemoveBG(BitmapSource source, byte tolerance = 24)
        {
            FormatConvertedBitmap bitmap = new(source, System.Windows.Media.PixelFormats.Bgra32, null, 0);

            int width = bitmap.PixelWidth;
            int height = bitmap.PixelHeight;
            int stride = checked(width * 4);
            byte[] pixels = new byte[checked(stride * height)];
            bitmap.CopyPixels(pixels, stride, 0);

            byte bgBlue = pixels[0];
            byte bgGreem = pixels[1];
            byte bgRed = pixels[2];

            if (pixels[3] == 0)
            {
                return source;
            }

            bool[] visited = new bool[checked(width * height)];
            Stack<int> pending = new();

            pending.Push(0);
            visited[0] = true;

            while (pending.Count > 0)
            {
                int pixelIndex = pending.Pop();
                int offset = (pixelIndex / width * stride) + (pixelIndex % width * 4);

                if (pixels[offset + 3] == 0
                    || Math.Abs(pixels[offset] - bgBlue) > tolerance
                    || Math.Abs(pixels[offset + 1] - bgGreem) > tolerance
                    || Math.Abs(pixels[offset + 2] - bgRed) > tolerance)
                {
                    continue;
                }

                pixels[offset] = 0;
                pixels[offset + 1] = 0;
                pixels[offset + 2] = 0;
                pixels[offset + 3] = 0;

                int x = pixelIndex % width;
                int y = pixelIndex / width;

                AddNeighbor(pixelIndex - 1, x > 0);
                AddNeighbor(pixelIndex + 1, x < width - 1);
                AddNeighbor(pixelIndex - width, y > 0);
                AddNeighbor(pixelIndex + width, y < height - 1);
            }

            BitmapSource result = BitmapSource.Create(width, height, bitmap.DpiX, bitmap.DpiY, System.Windows.Media.PixelFormats.Bgra32, null, pixels, stride);

            result.Freeze();
            return result;

            void AddNeighbor(int index, bool isInBounds)
            {
                if (isInBounds && !visited[index])
                {
                    visited[index] = true;
                    pending.Push(index);
                }
            }
        }

        private void PetWindow_Closed(object sender, EventArgs e)
        {
            if (sender is PetWindow pet)
            {
                pet.Closed -= PetWindow_Closed; // unsubscribe the window

                PetListItem item = pets.FirstOrDefault(entry => entry.Pet == pet);

                if (item is not null)
                {
                    pets.Remove(item);
                    UpdateGuh();
                }
            }
        }

        private void PetsCombobox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            KillButton.IsEnabled = PetsCombobox.SelectedItem is PetListItem;
            SelectedPet = PetsCombobox.SelectedItem as PetListItem;
        }

        private void FpsTextbox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
            fps = int.TryParse(FpsTextbox.Text, out int result) ? result : 30;

        private void ScaleTextbox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
            scale = float.TryParse(ScaleTextbox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float result) ? result : 0.5f;

        private void TransparentCheckbox_Checked(object sender, RoutedEventArgs e) =>
            transparent = TransparentCheckbox.IsChecked ?? false;

        private void MovementCombobox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) =>
            behavior = MovementCombobox.SelectedIndex;

        private void SpeedTextbox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
            moveSpeed = int.TryParse(SpeedTextbox.Text, out int result) ? result : 280;

        private void AnimatedCheckbox_Checked(object sender, RoutedEventArgs e) =>
            animated = AnimatedCheckbox.IsChecked ?? true;
        private void KillButton_Click(object sender, RoutedEventArgs e)
        {
            if (PetsCombobox.SelectedItem is PetListItem item)
            {
                item.Pet.Close();
            }
        }

        private void KillAllButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (PetListItem item in pets.ToArray())
            {
                item.Pet.Close();
            }

            pets.Clear();
        }
    }
}