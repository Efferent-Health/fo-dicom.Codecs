using System;
using System.Buffers.Binary;
using FellowOakDicom.Imaging.Codec;
using FellowOakDicom.IO.Buffer;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FellowOakDicom.Imaging.NativeCodec.Test
{
    /// <summary>
    /// Regression coverage for an HTJ2K codestream that ends too early. OpenJPH runs in
    /// resilient mode, where it decodes whatever is there and only logs that the
    /// codestream was cut, so the caller got a picture with wrong pixels and no error.
    /// A cut inside the main header makes OpenJPH throw instead, and that exception
    /// has to stop at the native boundary.
    /// </summary>
    [TestClass]
    public class HtJpeg2000TruncatedUnitTest
    {
        private const ushort Width = 64;
        private const ushort Height = 48;

        [TestInitialize]
        public void Initialization()
        {
            new DicomSetupBuilder()
                .RegisterServices(s => s.AddFellowOakDicom().AddTranscoderManager<NativeTranscoderManager>())
                .SkipValidation()
                .Build();
        }

        private static DicomDataset BuildEncoded(string syntax, ushort bitsAllocated, ushort samplesPerPixel)
        {
            var dataset = new DicomDataset(DicomTransferSyntax.ExplicitVRLittleEndian);
            dataset.AddOrUpdate(DicomTag.SOPClassUID, DicomUID.SecondaryCaptureImageStorage);
            dataset.AddOrUpdate(DicomTag.SOPInstanceUID, DicomUID.Generate());
            dataset.AddOrUpdate(DicomTag.Rows, Height);
            dataset.AddOrUpdate(DicomTag.Columns, Width);
            dataset.AddOrUpdate(DicomTag.SamplesPerPixel, samplesPerPixel);
            dataset.AddOrUpdate(DicomTag.PhotometricInterpretation, samplesPerPixel == 3 ? "RGB" : "MONOCHROME2");
            dataset.AddOrUpdate(DicomTag.BitsAllocated, bitsAllocated);
            dataset.AddOrUpdate(DicomTag.BitsStored, bitsAllocated);
            dataset.AddOrUpdate(DicomTag.HighBit, (ushort)(bitsAllocated - 1));
            dataset.AddOrUpdate(DicomTag.PixelRepresentation, (ushort)0);
            dataset.AddOrUpdate(DicomTag.NumberOfFrames, 1);
            if (samplesPerPixel == 3)
                dataset.AddOrUpdate(DicomTag.PlanarConfiguration, (ushort)0);

            // A gradient in every direction, with the low byte of a 16-bit sample first.
            var bytesPerSample = bitsAllocated / 8;
            var pixels = new byte[Width * Height * samplesPerPixel * bytesPerSample];
            for (var i = 0; i < Width * Height * samplesPerPixel; i++)
            {
                var pixel = i / samplesPerPixel;
                var value = pixel % Width + 2 * (pixel / Width) + 40 * (i % samplesPerPixel);
                if (bytesPerSample == 2)
                {
                    value *= 251;
                    pixels[i * 2 + 1] = (byte)(value >> 8);
                }
                pixels[i * bytesPerSample] = (byte)value;
            }

            DicomPixelData.Create(dataset, true).AddFrame(new MemoryByteBuffer(pixels));

            return dataset.Clone(DicomTransferSyntax.Parse(syntax));
        }

        private static byte[] GetCodestream(DicomDataset encoded)
        {
            var frame = DicomPixelData.Create(encoded).GetFrame(0).Data;

            // Leave out the padding byte that can follow the EOC marker.
            var length = frame.Length;
            while (frame[length - 2] != 0xFF || frame[length - 1] != 0xD9)
            {
                length--;
            }

            return frame[..length];
        }

        private static int FindFirstTilePart(byte[] codestream)
        {
            var position = 0;
            while (codestream[position] != 0xFF || codestream[position + 1] != 0x90)
            {
                position++;
            }

            return position;
        }

        private static byte[] Decode(DicomDataset encoded, byte[] codestream)
        {
            var fragments = new DicomOtherByteFragment(DicomTag.PixelData);
            fragments.Fragments.Add(new MemoryByteBuffer(codestream));

            var dataset = encoded.Clone();
            dataset.AddOrUpdate(fragments);

            var decoded = dataset.Clone(DicomTransferSyntax.ExplicitVRLittleEndian);
            return DicomPixelData.Create(decoded).GetFrame(0).Data;
        }

        [TestMethod]
        [DataRow("1.2.840.10008.1.2.4.201", (ushort)8, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.201", (ushort)16, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.201", (ushort)8, (ushort)3)]
        [DataRow("1.2.840.10008.1.2.4.202", (ushort)16, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.203", (ushort)8, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.203", (ushort)16, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.203", (ushort)8, (ushort)3)]
        public void DecodeTruncatedHtJpeg2000ReportsError(string syntax, ushort bitsAllocated, ushort samplesPerPixel)
        {
            var encoded = BuildEncoded(syntax, bitsAllocated, samplesPerPixel);
            var codestream = GetCodestream(encoded);

            // From right after the first SOT marker to one byte of picture data missing. This
            // includes the cuts between two tile-parts, where no packet is damaged.
            for (var length = FindFirstTilePart(codestream) + 2; length < codestream.Length - 2; length++)
            {
                var e = Assert.ThrowsExactly<DicomCodecException>(
                    () => Decode(encoded, codestream[..length]),
                    $"No error with {length} of {codestream.Length} bytes.");
                StringAssert.Contains(e.Message, "codestream is truncated");
            }
        }

        [TestMethod]
        public void DecodeHtJpeg2000TruncatedInMainHeaderReportsErrorInsteadOfCrashing()
        {
            var encoded = BuildEncoded("1.2.840.10008.1.2.4.201", 16, 1);
            var codestream = GetCodestream(encoded);

            for (var length = 1; length < FindFirstTilePart(codestream) + 2; length++)
            {
                Assert.ThrowsExactly<DicomCodecException>(
                    () => Decode(encoded, codestream[..length]),
                    $"No error with {length} of {codestream.Length} bytes.");
            }
        }

        /// <summary>
        /// The control: without its EOC marker the codestream still holds the whole
        /// picture, so it must decode to the same pixels as before.
        /// </summary>
        [TestMethod]
        [DataRow("1.2.840.10008.1.2.4.201", (ushort)8, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.201", (ushort)16, (ushort)1)]
        [DataRow("1.2.840.10008.1.2.4.202", (ushort)8, (ushort)3)]
        [DataRow("1.2.840.10008.1.2.4.203", (ushort)16, (ushort)1)]
        public void DecodeHtJpeg2000WithoutEndMarkerStillDecodes(string syntax, ushort bitsAllocated, ushort samplesPerPixel)
        {
            var encoded = BuildEncoded(syntax, bitsAllocated, samplesPerPixel);
            var codestream = GetCodestream(encoded);
            var expected = Decode(encoded, codestream);

            CollectionAssert.AreEqual(expected, Decode(encoded, codestream[..^1]));
            CollectionAssert.AreEqual(expected, Decode(encoded, codestream[..^2]));
        }

        /// <summary>
        /// The encoder may leave the number of tile-parts undeclared (TNsot = 0). Without an
        /// EOC marker such a codestream must still decode if its last tile-part is complete.
        /// </summary>
        [TestMethod]
        public void DecodeHtJpeg2000WithoutEndMarkerAndTilePartCountStillDecodes()
        {
            var encoded = BuildEncoded("1.2.840.10008.1.2.4.201", 16, 1);
            var codestream = GetCodestream(encoded);
            var expected = Decode(encoded, codestream);

            var position = FindFirstTilePart(codestream);
            while (codestream[position + 1] == 0x90)
            {
                codestream[position + 11] = 0;
                position += BinaryPrimitives.ReadInt32BigEndian(codestream.AsSpan(position + 6));
            }

            CollectionAssert.AreEqual(expected, Decode(encoded, codestream[..^2]));
            Assert.ThrowsExactly<DicomCodecException>(() => Decode(encoded, codestream[..^3]));
        }
    }
}
