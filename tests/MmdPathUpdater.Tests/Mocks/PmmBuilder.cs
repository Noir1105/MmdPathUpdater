using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MmdPathUpdater.Formats;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// Makes pretend .pmm files for tests, following the "0002" layout that
    /// PmmFile reads. The animation data between the slots is filled with
    /// meaningless bytes of exactly the right length, which is all the reader cares about.
    /// All locations used with it are invented; no real asset is involved.
    /// </summary>
    public sealed class PmmBuilder
    {
        public sealed class Model
        {
            public string Name = "Sample model";
            public string EnglishName = "Sample model";
            public string Path = @"C:\MMD\Models\Sample\sample.pmx";
            public int Bones = 3;
            public int Morphs = 2;
            public int Ik = 1;
            public int OutsideParents = 2;
            public int BoneKeys = 4;
            public int MorphKeys = 2;
            public int SettingKeys = 1;
        }

        public sealed class Accessory
        {
            public string Name = "stage.x";
            public string Path = @"C:\MMD\Accessories\Stage\stage.x";
            public int Keys = 1;
        }

        public sealed class Slot
        {
            public PathKind Kind;
            public int Offset;
            public string Text;
        }

        public enum Ending
        {
            /// <summary>Nothing after the tail (MMD before 9.24).</summary>
            Nothing,

            /// <summary>One flag byte with value 0.</summary>
            FlagOff,

            /// <summary>Flag byte 1, then five bytes per model (MMD 9.24+).</summary>
            PerModel
        }

        public readonly List<Model> Models = new List<Model>();
        public readonly List<Accessory> Accessories = new List<Accessory>();
        public string SoundPath = "";
        public bool SoundOn;
        public string VideoPath = "";
        public bool VideoOn;
        public string PicturePath = "";
        public bool PictureOn;
        public Ending End = Ending.PerModel;
        public int CameraKeys = 2;
        public int LightKeys = 1;
        public int GravityKeys = 1;
        public int ShadowKeys = 1;

        /// <summary>Real files have old bytes left after the end of each location. Mimic that.</summary>
        public bool LeftoverBytes = true;

        public string Magic = "Polygon Movie maker 0002";
        public Encoding Encoding = Encoding.GetEncoding(932);

        /// <summary>Where each non-empty slot was written. Filled by <see cref="Build"/>.</summary>
        public readonly List<Slot> ExpectedSlots = new List<Slot>();

        private Random _filler;
        private MemoryStream _out;

        /// <summary>Two models, two accessories and a sound file: a small but complete project.</summary>
        public static PmmBuilder Typical()
        {
            var builder = new PmmBuilder { SoundPath = @"C:\MMD\Music\song.wav", SoundOn = true };
            builder.Models.Add(new Model());
            builder.Models.Add(new Model
            {
                Name = "ステージ", EnglishName = "Stage", Path = @"C:\MMD\Stages\ステージ\stage.pmx",
                Bones = 12, Morphs = 0, Ik = 0, OutsideParents = 13, BoneKeys = 20, MorphKeys = 0, SettingKeys = 0,
            });
            builder.Accessories.Add(new Accessory());
            builder.Accessories.Add(new Accessory
            {
                Name = "AutoLuminous.x", Path = @"C:\MMD\Effects\AutoLuminous\AutoLuminous.x", Keys = 3,
            });
            return builder;
        }

        public PmmBuilder With(Action<PmmBuilder> change)
        {
            change(this);
            return this;
        }

        public byte[] Build()
        {
            ExpectedSlots.Clear();
            _filler = new Random(12345);
            _out = new MemoryStream();

            // Header
            byte[] magic = Encoding.ASCII.GetBytes(Magic);
            _out.Write(magic, 0, magic.Length);
            _out.WriteByte(0);
            Fill(30 - magic.Length - 1);
            Fill(16);
            Fill(7);
            Fill(1);
            _out.WriteByte((byte)Models.Count);

            // Models
            for (int m = 0; m < Models.Count; m++)
            {
                Model model = Models[m];
                _out.WriteByte((byte)m);
                ShortText(model.Name);
                ShortText(model.EnglishName);
                WriteSlot(PathKind.Model, model.Path);
                Fill(1);
                Int(model.Bones);
                for (int i = 0; i < model.Bones; i++) ShortText("bone" + i);
                Int(model.Morphs);
                for (int i = 0; i < model.Morphs; i++) ShortText("モーフ" + i);
                Int(model.Ik);
                Fill(4 * model.Ik);
                Int(model.OutsideParents);
                Fill(4 * model.OutsideParents);
                Fill(22);
                _out.WriteByte(5);
                Fill(5);
                Fill(8);
                Fill(58 * model.Bones);
                Int(model.BoneKeys);
                Fill(62 * model.BoneKeys);
                Fill(17 * model.Morphs);
                Int(model.MorphKeys);
                Fill(21 * model.MorphKeys);
                int setting = 14 + model.Ik + 8 * model.OutsideParents;
                Fill(setting);
                Int(model.SettingKeys);
                Fill((setting + 4) * model.SettingKeys);
                Fill(31 * model.Bones + 4 * model.Morphs + model.Ik + 16 * model.OutsideParents);
                Fill(7);
            }

            // Camera and light
            Fill(78); Int(CameraKeys); Fill(82 * CameraKeys); Fill(37);
            Fill(37); Int(LightKeys); Fill(41 * LightKeys); Fill(24);

            // Accessories
            Fill(5);
            _out.WriteByte((byte)Accessories.Count);
            foreach (Accessory accessory in Accessories) FixedText(accessory.Name, 100);
            for (int a = 0; a < Accessories.Count; a++)
            {
                Accessory accessory = Accessories[a];
                _out.WriteByte((byte)a);
                FixedText(accessory.Name, 100);
                WriteSlot(PathKind.Accessory, accessory.Path);
                Fill(52);
                Int(accessory.Keys);
                Fill(55 * accessory.Keys);
                Fill(39);
            }

            // Settings, with the three media slots
            Fill(28);
            _out.WriteByte((byte)(SoundOn ? 1 : 0));
            WriteSlot(PathKind.Sound, SoundPath);
            Fill(12);
            WriteSlot(PathKind.Video, VideoPath);
            Int(VideoOn ? 1 : 0);
            Fill(12);
            WriteSlot(PathKind.Picture, PicturePath);
            _out.WriteByte((byte)(PictureOn ? 1 : 0));

            // Tail
            Fill(21);
            Fill(21); Fill(34); Int(GravityKeys); Fill(38 * GravityKeys);
            Fill(5); Fill(18); Int(ShadowKeys); Fill(22 * ShadowKeys);
            Fill(92);

            if (End == Ending.FlagOff)
            {
                _out.WriteByte(0);
            }
            else if (End == Ending.PerModel)
            {
                _out.WriteByte(1);
                Fill(5 * Models.Count);
            }

            return _out.ToArray();
        }

        private void WriteSlot(PathKind kind, string path)
        {
            int offset = (int)_out.Position;
            byte[] bytes = Encoding.GetBytes(path ?? "");
            if (bytes.Length > PmmFile.SlotSize - 1) throw new ArgumentException("location too long for a slot");
            _out.Write(bytes, 0, bytes.Length);
            _out.WriteByte(0);
            int rest = PmmFile.SlotSize - bytes.Length - 1;
            if (LeftoverBytes) Fill(rest); else _out.Write(new byte[rest], 0, rest);
            if (bytes.Length > 0) ExpectedSlots.Add(new Slot { Kind = kind, Offset = offset, Text = path });
        }

        private void ShortText(string text)
        {
            byte[] bytes = Encoding.GetBytes(text);
            _out.WriteByte((byte)bytes.Length);
            _out.Write(bytes, 0, bytes.Length);
        }

        private void FixedText(string text, int size)
        {
            byte[] bytes = Encoding.GetBytes(text);
            _out.Write(bytes, 0, bytes.Length);
            _out.WriteByte(0);
            Fill(size - bytes.Length - 1);
        }

        private void Int(int value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            _out.Write(bytes, 0, 4);
        }

        /// <summary>Meaningless bytes, never zero, the same on every run.</summary>
        private void Fill(int count)
        {
            for (int i = 0; i < count; i++) _out.WriteByte((byte)_filler.Next(1, 256));
        }
    }
}
