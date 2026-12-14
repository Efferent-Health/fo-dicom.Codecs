using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

using FellowOakDicom.Imaging.Codec;
using FellowOakDicom.IO;
using FellowOakDicom.IO.Buffer;

using FellowOakDicom.Imaging.NativeCodec.Jpeg;
using CommunityToolkit.HighPerformance;

namespace FellowOakDicom.Imaging.NativeCodec
{
    public enum TJINIT
    {
        /**
        * Initialize the TurboJPEG instance for compression.
        */
        TJINIT_COMPRESS,
        /**
        * Initialize the TurboJPEG instance for decompression.
        */
        TJINIT_DECOMPRESS,
        /**
        * Initialize the TurboJPEG instance for lossless transformation (both
        * compression and decompression.)
        */
        TJINIT_TRANSFORM
    }

    public enum J_COLOR_SPACE
    {
        JCS_UNKNOWN,            /* error/unspecified */
        JCS_GRAYSCALE,          /* monochrome */
        JCS_RGB,                /* red/green/blue */
        JCS_YCbCr,              /* Y/Cb/Cr (also known as YUV) */
        JCS_CMYK,               /* C/M/Y/K */
        JCS_YCCK
    }

    public enum TJPF
    {
        /**
         * RGB pixel format
         *
         * The red, green, and blue components in the image are stored in 3-sample
         * pixels in the order R, G, B from lowest to highest memory address within
         * each pixel.
         */
        TJPF_RGB,
        /**
         * BGR pixel format
         *
         * The red, green, and blue components in the image are stored in 3-sample
         * pixels in the order B, G, R from lowest to highest memory address within
         * each pixel.
         */
        TJPF_BGR,
        /**
         * RGBX pixel format
         *
         * The red, green, and blue components in the image are stored in 4-sample
         * pixels in the order R, G, B from lowest to highest memory address within
         * each pixel.  The X component is ignored when compressing/encoding and
         * undefined when decompressing/decoding.
         */
        TJPF_RGBX,
        /**
         * BGRX pixel format
         *
         * The red, green, and blue components in the image are stored in 4-sample
         * pixels in the order B, G, R from lowest to highest memory address within
         * each pixel.  The X component is ignored when compressing/encoding and
         * undefined when decompressing/decoding.
         */
        TJPF_BGRX,
        /**
         * XBGR pixel format
         *
         * The red, green, and blue components in the image are stored in 4-sample
         * pixels in the order R, G, B from highest to lowest memory address within
         * each pixel.  The X component is ignored when compressing/encoding and
         * undefined when decompressing/decoding.
         */
        TJPF_XBGR,
        /**
         * XRGB pixel format
         *
         * The red, green, and blue components in the image are stored in 4-sample
         * pixels in the order B, G, R from highest to lowest memory address within
         * each pixel.  The X component is ignored when compressing/encoding and
         * undefined when decompressing/decoding.
         */
        TJPF_XRGB,
        /**
         * Grayscale pixel format
         *
         * Each 1-sample pixel represents a luminance (brightness) level from 0 to
         * the maximum sample value (which is, for instance, 255 for 8-bit samples or
         * 4095 for 12-bit samples or 65535 for 16-bit samples.)
         */
        TJPF_GRAY,
        /**
         * RGBA pixel format
         *
         * This is the same as @ref TJPF_RGBX, except that when
         * decompressing/decoding, the X component is guaranteed to be equal to the
         * maximum sample value, which can be interpreted as an opaque alpha channel.
         */
        TJPF_RGBA,
        /**
         * BGRA pixel format
         *
         * This is the same as @ref TJPF_BGRX, except that when
         * decompressing/decoding, the X component is guaranteed to be equal to the
         * maximum sample value, which can be interpreted as an opaque alpha channel.
         */
        TJPF_BGRA,
        /**
         * ABGR pixel format
         *
         * This is the same as @ref TJPF_XBGR, except that when
         * decompressing/decoding, the X component is guaranteed to be equal to the
         * maximum sample value, which can be interpreted as an opaque alpha channel.
         */
        TJPF_ABGR,
        /**
         * ARGB pixel format
         *
         * This is the same as @ref TJPF_XRGB, except that when
         * decompressing/decoding, the X component is guaranteed to be equal to the
         * maximum sample value, which can be interpreted as an opaque alpha channel.
         */
        TJPF_ARGB,
        /**
         * CMYK pixel format
         *
         * Unlike RGB, which is an additive color model used primarily for display,
         * CMYK (Cyan/Magenta/Yellow/Key) is a subtractive color model used primarily
         * for printing.  In the CMYK color model, the value of each color component
         * typically corresponds to an amount of cyan, magenta, yellow, or black ink
         * that is applied to a white background.  In order to convert between CMYK
         * and RGB, it is necessary to use a color management system (CMS.)  A CMS
         * will attempt to map colors within the printer's gamut to perceptually
         * similar colors in the display's gamut and vice versa, but the mapping is
         * typically not 1:1 or reversible, nor can it be defined with a simple
         * formula.  Thus, such a conversion is out of scope for a codec library.
         * However, the TurboJPEG API allows for compressing packed-pixel CMYK images
         * into YCCK JPEG images (see #TJCS_YCCK) and decompressing YCCK JPEG images
         * into packed-pixel CMYK images.
         */
        TJPF_CMYK,
        /**
         * Unknown pixel format
         *
         * Currently this is only used by #tj3LoadImage8(), #tj3LoadImage12(), and
         * #tj3LoadImage16().
         */
        TJPF_UNKNOWN = -1
    };

    public enum TJCS
    {
        /**
        * RGB colorspace
        *
        * When generating the JPEG image, the R, G, and B components in the source
        * image are reordered into image planes, but no colorspace conversion or
        * subsampling is performed.  RGB JPEG images can be generated from and
        * decompressed to packed-pixel images with any of the extended RGB or
        * grayscale pixel formats, but they cannot be generated from or
        * decompressed to planar YUV images.
        */
        TJCS_RGB,
        /**
        * YCbCr colorspace
        *
        * YCbCr is not an absolute colorspace but rather a mathematical
        * transformation of RGB designed solely for storage and transmission.  YCbCr
        * images must be converted to RGB before they can be displayed.  In the
        * YCbCr colorspace, the Y (luminance) component represents the black & white
        * portion of the original image, and the Cb and Cr (chrominance) components
        * represent the color portion of the original image.  Historically, the
        * analog equivalent of this transformation allowed the same signal to be
        * displayed to both black & white and color televisions, but JPEG images
        * primarily use YCbCr because it optionally allows the color data to be
        * subsampled in order to reduce network and disk usage.  YCbCr is the most
        * common JPEG colorspace, and YCbCr JPEG images can be generated from and
        * decompressed to packed-pixel images with any of the extended RGB or
        * grayscale pixel formats.  YCbCr JPEG images can also be generated from
        * and decompressed to planar YUV images.
        */
        TJCS_YCbCr,
        /**
        * Grayscale colorspace
        *
        * The JPEG image retains only the luminance data (Y component), and any
        * color data from the source image is discarded.  Grayscale JPEG images can
        * be generated from and decompressed to packed-pixel images with any of the
        * extended RGB or grayscale pixel formats, or they can be generated from
        * and decompressed to planar YUV images.
        */
        TJCS_GRAY,
        /**
        * CMYK colorspace
        *
        * When generating the JPEG image, the C, M, Y, and K components in the
        * source image are reordered into image planes, but no colorspace conversion
        * or subsampling is performed.  CMYK JPEG images can only be generated from
        * and decompressed to packed-pixel images with the CMYK pixel format.
        */
        TJCS_CMYK,
        /**
        * YCCK colorspace
        *
        * YCCK (AKA "YCbCrK") is not an absolute colorspace but rather a
        * mathematical transformation of CMYK designed solely for storage and
        * transmission.  It is to CMYK as YCbCr is to RGB.  CMYK pixels can be
        * reversibly transformed into YCCK, and as with YCbCr, the chrominance
        * components in the YCCK pixels can be subsampled without incurring major
        * perceptual loss.  YCCK JPEG images can only be generated from and
        * decompressed to packed-pixel images with the CMYK pixel format.
        */
        TJCS_YCCK,
        /**
        * Default colorspace
        *
        * Generate a grayscale JPEG image if #TJPARAM_SUBSAMP is set to
        * #TJSAMP_GRAY, a YCCK JPEG image if the source image is CMYK, and a YCbCr
        * JPEG image otherwise.
        */
        TJCS_DEFAULT = -1
    };

    public enum DicomJpegSampleFactor
    {
        /**
   * 4:4:4 chrominance subsampling (no chrominance subsampling)
   *
   * The JPEG or YUV image will contain one chrominance component for every
   * pixel in the source image.
   */
        TJSAMP_444,
        /**
         * 4:2:2 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 2x1
         * block of pixels in the source image.
         */
        TJSAMP_422,
        /**
         * 4:2:0 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 2x2
         * block of pixels in the source image.
         */
        TJSAMP_420,
        /**
         * Grayscale
         *
         * The JPEG or YUV image will contain no chrominance components.
         */
        TJSAMP_GRAY,
        /**
         * 4:4:0 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 1x2
         * block of pixels in the source image.
         *
         * @note 4:4:0 subsampling is not fully accelerated in libjpeg-turbo.
         */
        TJSAMP_440,
        /**
         * 4:1:1 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 4x1
         * block of pixels in the source image.  All else being equal, a JPEG image
         * with 4:1:1 subsampling is almost exactly the same size as a JPEG image
         * with 4:2:0 subsampling, and in the aggregate, both subsampling methods
         * produce approximately the same perceptual quality.  However, 4:1:1 is
         * better able to reproduce sharp horizontal features.
         *
         * @note 4:1:1 subsampling is not fully accelerated in libjpeg-turbo.
         */
        TJSAMP_411,
        /**
         * 4:4:1 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 1x4
         * block of pixels in the source image.  All else being equal, a JPEG image
         * with 4:4:1 subsampling is almost exactly the same size as a JPEG image
         * with 4:2:0 subsampling, and in the aggregate, both subsampling methods
         * produce approximately the same perceptual quality.  However, 4:4:1 is
         * better able to reproduce sharp vertical features.
         *
         * @note 4:4:1 subsampling is not fully accelerated in libjpeg-turbo.
         */
        TJSAMP_441,
        /**
         * 4:1:0 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 4x2
         * block of pixels in the source image.  4:1:0 chrominance subsampling cannot
         * be used with YCCK JPEG images.
         *
         * @note 4:1:0 subsampling is not fully accelerated in libjpeg-turbo.
         */
        TJSAMP_410,
        /**
         * 2:4 chrominance subsampling
         *
         * The JPEG or YUV image will contain one chrominance component for every 2x4
         * block of pixels in the source image.  2:4 chrominance subsampling cannot
         * be used with YCCK JPEG images.
         *
         * @note 2:4 subsampling is not fully accelerated in libjpeg-turbo.
         */
        TJSAMP_24,
        /**
         * Unknown subsampling
         *
         * The JPEG image uses an unusual type of chrominance subsampling.  Such
         * images can be decompressed into packed-pixel images, but they cannot be
         * - decompressed into planar YUV images,
         * - losslessly transformed if #TJXOPT_CROP is specified and #TJXOPT_GRAY is
         * not specified, or
         * - partially decompressed using a cropping region.
         */
        TJSAMP_UNKNOWN = -1
    }

    public class DicomJpegParams : DicomCodecParams
    {
        public int Quality { get; set; }
        public int SmoothingFactor { get; set; }
        public bool ConvertColorSpaceToRGB { get; set; }
        public DicomJpegSampleFactor SampleFactor { get; set; }
        public int Predictor { get; set; }
        public int PointTransform { get; set; }

        public DicomJpegParams()
        {
            Quality = 90;
            SmoothingFactor = 0;
            ConvertColorSpaceToRGB = false;
            SampleFactor = DicomJpegSampleFactor.TJSAMP_422;
            Predictor = 1;
            PointTransform = 0;
        }
    }

    public abstract class DicomJpegCodec : IDicomCodec
    {
        public string Name
        {
            get
            {
                return TransferSyntax.UID.Name;
            }
        }

        public abstract DicomTransferSyntax TransferSyntax { get; }

        public DicomCodecParams GetDefaultParameters()
        {
            return new DicomJpegParams();
        }

        public abstract void Encode(
            DicomPixelData oldPixelData,
            DicomPixelData newPixelData,
            DicomCodecParams parameters);

        public abstract void Decode(
            DicomPixelData oldPixelData,
            DicomPixelData newPixelData,
            DicomCodecParams parameters);
    }

    namespace Jpeg
    {
        public enum JpegMode : int
        {
            Baseline,
            Sequential,
            SpectralSelection,
            Progressive,
            Lossless
        };

        public abstract class JpegNativeCodec
        {
            public abstract void Encode(DicomPixelData oldPixelData, DicomPixelData newPixelData, DicomJpegParams jpegParams, int frame);
            public abstract void Decode(DicomPixelData oldPixelData, DicomPixelData newPixelData, DicomJpegParams jpegParams, int frame);

            internal abstract int ScanHeaderForPrecision(DicomPixelData pixelData, bool isjPEG, int frame = 0);
            //internal MemoryStream MemoryBuffer;
            //internal PinnedByteArray DataArray;
            internal JpegMode Mode;
            internal int Predictor;
            internal int PointTransform;
            internal int Bits;
        };

        // High-level JPEG codec over libjpeg-turbo. All of the per-field codec
        // orchestration lives in the native glue (Dicom.Imaging.Codec.Jpeg.cpp);
        // this managed layer only marshals buffers and parameters across a small,
        // stable ABI:
        //  DicomJpegEncode / DicomJpegDecode / DicomJpegReadPrecision / DicomJpegFreeBuffer
        public class JpegCodec : JpegNativeCodec
        {
            public class SafeCodecHandle : SafeHandle
            {
                public SafeCodecHandle() : base(IntPtr.Zero, true) { }
                public override bool IsInvalid => handle == IntPtr.Zero;
                protected override bool ReleaseHandle()
                {
                    if (Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64))
                    {
                        Tj3Destroy_win(handle);
                    }
                    else
                    {
                        Tj3Destroy(handle);
                    }

                    return true;
                }
            }

            // ---- Native ABI (Windows: Dicom.Native.dll) ----
            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegEncode")]
            private static extern unsafe int DicomJpegEncode_win(
                byte* pixelData, uint width, uint height, int inputComponents, int inColorSpace,
                int mode, int dataPrecision, int quality, int smoothingFactor, int predictor,
                int pointTransform, int sampleFactor, uint rowStride,
                byte* outBuffer, out ulong outSize, out int outJpegColorSpace,
                byte[] errorMessage, uint errorMessageSize);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegTurboEncode")]
            private static extern unsafe int DicomJpegTurboEncode_win(
                byte* pixelData, uint width, uint height, int pixelFormat,
                int mode, int dataPrecision, int quality, int sampleFactor,
                uint rowStride, byte* outBuffer, out ulong outSize, out int outJpegColorSpace);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegDecode")]
            private static extern unsafe int DicomJpegDecode_win(
                byte* jpegData, uint jpegSize, int convertColorSpaceToRGB, int isSigned,
                byte[] outPixels, out uint outSize, out uint outWidth, out uint outHeight,
                out int outComponents, out int outPrecision, out int outColorSpace, out uint outRowSize,
                byte[] errorMessage, uint errorMessageSize);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegReadPrecision")]
            private static extern unsafe int DicomJpegReadPrecision_win(
                byte* jpegData, uint jpegSize, out int outPrecision, byte[] errorMessage, uint errorMessageSize);


            // ---- Native ABI (Unix: Dicom.Native[.so/.dylib]) ----
            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegEncode")]
            private static extern unsafe int DicomJpegEncode(
                byte* pixelData, uint width, uint height, int inputComponents, int inColorSpace,
                int mode, int dataPrecision, int quality, int smoothingFactor, int predictor,
                int pointTransform, int sampleFactor, uint rowStride,
                byte* outBuffer, out ulong outSize, out int outJpegColorSpace,
                byte[] errorMessage, uint errorMessageSize);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegDecode")]
            private static extern unsafe int DicomJpegDecode(
                byte* jpegData, uint jpegSize, int convertColorSpaceToRGB, int isSigned,
                byte[] outPixels, out uint outSize, out uint outWidth, out uint outHeight,
                out int outComponents, out int outPrecision, out int outColorSpace, out uint outRowSize,
                byte[] errorMessage, uint errorMessageSize);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DicomJpegReadPrecision")]
            private static extern unsafe int DicomJpegReadPrecision(byte* jpegData, uint jpegSize, out int outPrecision, byte[] errorMessage, uint errorMessageSize);


            // Methods for encoding and decoding on macOs or linux (x64/arm64)

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3Init")]
            private static extern SafeCodecHandle CreateCodecHandle(TJINIT initType);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3JpegBufferSize")]
            private static extern ulong Tj3JpegBufferSize(int width, int height, int sampleFactor);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "EncodeFrame")]
            private static extern unsafe int EncodeFrame(SafeCodecHandle encoder, void* srcBuf,
                           int width, int height, TJPF pixelFormat, int dataPrecision, int mode, int quality,
                           int sampleFactor, int predictor, void* jpegBuf, ulong* jpegSize, out TJCS outJpegColorSpace);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3DecompressHeader3")]
            private static extern unsafe int Tj3DecompressHeader3(SafeCodecHandle decoder, void* jpegBuf, ulong jpegSize, out int dataPrecision,
                            out int width, out int height, out TJPF pixelFormat, out int samplesPerPixel);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DecodeFrame")]
            private static extern unsafe int DecodeFrame(SafeCodecHandle decoder, int dataPrecision, void* jpegBuf, ulong jpegSize,
                            void* dstBuf, TJPF pixelFormat, out TJCS jpegColorSpace);

            [DllImport("Dicom.Native", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3Destroy")]
            private static extern void Tj3Destroy(IntPtr codec);


            // Methods for encoding and decoding on windowns (x64/arm64)
            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3Init")]
            private static extern SafeCodecHandle CreateCodecHandle_win(TJINIT initType);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3JpegBufferSize")]
            private static extern ulong Tj3JpegBufferSize_win(int width, int height, int sampleFactor);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "EncodeFrame")]
            private static extern unsafe int EncodeFrame_win(SafeCodecHandle encoder, void* srcBuf,
                           int width, int height, TJPF pixelFormat, int dataPrecision, int mode, int quality,
                           int sampleFactor, int predictor, void* jpegBuf, ulong* jpegSize, out TJCS outJpegColorSpace);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3DecompressHeader3")]
            private static extern unsafe int Tj3DecompressHeader3_win(SafeCodecHandle decoder, void* jpegBuf, ulong jpegSize, out int dataPrecision,
                            out int width, out int height, out TJPF pixelFormat, out int samplesPerPixel);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "DecodeFrame")]
            private static extern unsafe int DecodeFrame_win(SafeCodecHandle decoder, int dataPrecision, void* jpegBuf, ulong jpegSize,
                            void* dstBuf, TJPF pixelFormat, out TJCS jpegColorSpace);

            [DllImport("Dicom.Native.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "Tj3Destroy")]
            private static extern void Tj3Destroy_win(IntPtr codec);


            public JpegCodec(JpegMode mode, int predictor, int point_transform, int bits)
            {
                Mode = mode;
                Predictor = predictor;
                PointTransform = point_transform;
                Bits = bits;
            }

            public static TJPF getPixelFormat(PhotometricInterpretation photometricInterpretation)
            {
                if (photometricInterpretation == PhotometricInterpretation.Rgb)
                    return TJPF.TJPF_RGB;
                else if (photometricInterpretation == PhotometricInterpretation.Monochrome1 || photometricInterpretation == PhotometricInterpretation.Monochrome2
                            || photometricInterpretation == PhotometricInterpretation.PaletteColor)
                    return TJPF.TJPF_GRAY;
                else if (photometricInterpretation == PhotometricInterpretation.PaletteColor)
                    return TJPF.TJPF_UNKNOWN;
                else if (photometricInterpretation == PhotometricInterpretation.YbrFull || photometricInterpretation == PhotometricInterpretation.YbrFull422 || photometricInterpretation == PhotometricInterpretation.YbrPartial422)
                    return TJPF.TJPF_RGB;
                else
                    return TJPF.TJPF_UNKNOWN;
            }

            private static string ErrorText(byte[] buffer)
            {
                int len = Array.IndexOf(buffer, (byte)0);
                if (len < 0) len = buffer.Length;
                return System.Text.Encoding.ASCII.GetString(buffer, 0, len);
            }

            public override unsafe void Encode(DicomPixelData oldPixelData, DicomPixelData newPixelData, DicomJpegParams jpegParams, int frame)
            {
                if (Platform.Current == Platform.Type.unsupported)
                {
                    throw new InvalidOperationException("Unsupported OS Platform");
                }

                if ((oldPixelData.PhotometricInterpretation == PhotometricInterpretation.YbrIct) || (oldPixelData.PhotometricInterpretation == PhotometricInterpretation.YbrRct))
                    throw new DicomCodecException($"Photometric Interpretation {oldPixelData.PhotometricInterpretation} not supported by JPEG encoder!");

                PinnedByteArray frameArray;

                if (oldPixelData.BitsAllocated == 16 && oldPixelData.BitsStored <= 8)
                {
                    IByteBuffer frameBuffer = oldPixelData.GetFrame(frame);
                    frameArray = new PinnedByteArray(ByteConverter.UnpackLow16(frameBuffer).Data);
                }
                else
                {
                    frameArray = new PinnedByteArray(oldPixelData.GetFrame(frame).Data);

                    if (oldPixelData.PhotometricInterpretation == PhotometricInterpretation.YbrFull422)
                    {
                        if (!IsJpegBuffer(frameArray.Data))
                        {
                            frameArray = new PinnedByteArray(PixelDataConverter.YbrFull422ToRgb(new MemoryByteBuffer(frameArray.Data), oldPixelData.Width).Data);
                        }
                        else
                        {
                            throw new DicomCodecException($"This frame buffer number => {frame} is corrupted. JPEG encoding is not supported.");
                        }
                    }
                }

                try
                {
                    if (oldPixelData.PlanarConfiguration == PlanarConfiguration.Planar && oldPixelData.SamplesPerPixel > 1)
                    {
                        if (oldPixelData.SamplesPerPixel != 3 || oldPixelData.BitsStored > 8)
                            throw new DicomCodecException("Planar reconfiguration only implemented for SamplesPerPixel=3 && BitsStored <= 8");

                        newPixelData.PlanarConfiguration = PlanarConfiguration.Interleaved;
                        frameArray = new PinnedByteArray(PixelDataConverter.PlanarToInterleaved24(new MemoryByteBuffer(frameArray.Data)).Data);
                    }

                    if (oldPixelData.PhotometricInterpretation == PhotometricInterpretation.PaletteColor &&
                                (Mode == JpegMode.Baseline || Mode == JpegMode.Sequential))
                    {
                        //throw new DicomCodecException("Lossy JPEG compression is not supported for PALETTE COLOR images because quantization alters color lookup table indices. " +
                        //        "Use a lossless transfer syntax or convert the pixel data to RGB before encoding.");

                        Mode = JpegMode.Lossless;
                    }

                    TJPF pixelFormat = getPixelFormat(oldPixelData.PhotometricInterpretation);
                    
                    if (Mode == JpegMode.Baseline ||  Mode == JpegMode.Sequential)
                    {
                        if (pixelFormat.Equals(TJPF.TJPF_RGB))
                            jpegParams.SampleFactor = DicomJpegSampleFactor.TJSAMP_422;
                        else if (pixelFormat.Equals(TJPF.TJPF_GRAY))
                            jpegParams.SampleFactor = DicomJpegSampleFactor.TJSAMP_GRAY;
                    }
                    else
                    {
                        if (pixelFormat.Equals(TJPF.TJPF_RGB))
                            jpegParams.SampleFactor = DicomJpegSampleFactor.TJSAMP_444;
                        else if (pixelFormat.Equals(TJPF.TJPF_GRAY))
                            jpegParams.SampleFactor = DicomJpegSampleFactor.TJSAMP_GRAY;
                    }

                    var isWindows = Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64);
                    var maxBufferJpegSize = isWindows ? Tj3JpegBufferSize_win(oldPixelData.Width, oldPixelData.Height, (int)jpegParams.SampleFactor) 
                                    : Tj3JpegBufferSize(oldPixelData.Width, oldPixelData.Height, (int)jpegParams.SampleFactor) ;
                    
                    var pool = ArrayPool<byte>.Shared;
                    byte[] jpegData = pool.Rent((int)maxBufferJpegSize);
                    ulong outSize = (ulong)jpegData.Length;

                    try
                    {
                        fixed (byte* jpegDataPtr = jpegData)
                        {
                            void* sourceframePtr = (void*)frameArray.Pointer;
                            var samplefactor = (int)jpegParams.SampleFactor;

                            SafeCodecHandle encoder;

                            if (isWindows)
                            {
                                encoder = CreateCodecHandle_win(TJINIT.TJINIT_COMPRESS);
                            }
                            else
                            {
                                encoder = CreateCodecHandle(TJINIT.TJINIT_COMPRESS);
                            }

                            using (encoder)
                            {
                                int result = -1;
                                TJCS outJpegColorSpace = TJCS.TJCS_DEFAULT;

                                if (isWindows)
                                {
                                    result = EncodeFrame_win(encoder, sourceframePtr, oldPixelData.Width, oldPixelData.Height, pixelFormat, Bits, (int)Mode,
                                        jpegParams.Quality, (int)jpegParams.SampleFactor, jpegParams.Predictor, jpegDataPtr, &outSize, out outJpegColorSpace);
                                }
                                else
                                {
                                    result = EncodeFrame(encoder, sourceframePtr, oldPixelData.Width, oldPixelData.Height, pixelFormat, Bits, (int)Mode,
                                        jpegParams.Quality, (int)jpegParams.SampleFactor, jpegParams.Predictor, jpegDataPtr, &outSize, out outJpegColorSpace);
                                }

                                if (result != 0)
                                    throw new DicomCodecException("Unable to JPEG encode pixel data.");

                                var encoded = new byte[outSize];
                                Buffer.BlockCopy(jpegData, 0, encoded, 0, (int)outSize);

                                if (oldPixelData.PhotometricInterpretation == PhotometricInterpretation.Rgb
                                    && outJpegColorSpace == TJCS.TJCS_YCbCr)
                                {
                                    newPixelData.PhotometricInterpretation = PhotometricInterpretation.YbrFull422;
                                }
                                else if (oldPixelData.PhotometricInterpretation == PhotometricInterpretation.YbrFull422)
                                {
                                    newPixelData.PhotometricInterpretation = PhotometricInterpretation.Rgb;
                                }

                                IByteBuffer buffer;

                                if (outSize >= NativeTranscoderManager.MemoryBufferThreshold || oldPixelData.NumberOfFrames > 1)
                                {
                                    buffer = new TempFileBuffer(encoded);
                                    buffer = EvenLengthBuffer.Create(buffer);
                                }
                                else
                                {
                                    buffer = new MemoryByteBuffer(encoded);
                                }

                                if (oldPixelData.NumberOfFrames == 1)
                                    buffer = EvenLengthBuffer.Create(buffer);

                                newPixelData.AddFrame(buffer);
                            }
                        }
                    }
                    finally
                    {
                        if (jpegData != null)
                        {
                            pool.Return(jpegData);
                            jpegData = null;
                        }
                    }
                }
                catch (DicomCodecException e)
                {
                    throw new DicomCodecException(e.Message + " => " + e.StackTrace);
                }
                finally
                {
                    frameArray?.Dispose();
                    frameArray = null;
                }
            }

            public override unsafe void Decode(DicomPixelData oldPixelData, DicomPixelData newPixelData, DicomJpegParams jpegParams, int frame)
            {
                if (Platform.Current == Platform.Type.unsupported)
                {
                    throw new InvalidOperationException("Unsupported OS Platform");
                }

                PinnedByteArray jpegArray = new PinnedByteArray(this.TrytoFixPixelData(oldPixelData.GetFrame(frame).Data));

                try
                {
                    if (oldPixelData.PhotometricInterpretation != PhotometricInterpretation.Rgb)
                    {
                        jpegParams.ConvertColorSpaceToRGB = true;
                    }

                    newPixelData.PhotometricInterpretation = oldPixelData.PhotometricInterpretation;

                    byte* jpegPtr = (byte*)(void*)jpegArray.Pointer;

                    SafeCodecHandle decoder;

                    if (Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64))
                    {
                        decoder = CreateCodecHandle_win(TJINIT.TJINIT_DECOMPRESS);
                    }
                    else
                    {
                        decoder = CreateCodecHandle(TJINIT.TJINIT_DECOMPRESS);
                    }

                    using (decoder)
                    {
                        int result = -1;
                        int width, height, dataPrecision, samplesPerPixel;
                        TJPF pixelFormat = TJPF.TJPF_UNKNOWN;

                        if (Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64))
                        {
                            result = Tj3DecompressHeader3_win(decoder, jpegPtr, (ulong)jpegArray.Data.Length, out dataPrecision,
                                        out width, out height, out pixelFormat, out samplesPerPixel);
                        }
                        else
                        {
                            result = Tj3DecompressHeader3(decoder, jpegPtr, (ulong)jpegArray.Data.Length, out dataPrecision,
                                        out width, out height, out pixelFormat, out samplesPerPixel);
                        }

                        if (result != 0)
                            throw new DicomCodecException("JPEG decode failed to read bitstream header.");

                        var pixelsize = dataPrecision > 8 ? 2 : 1;
                        var uncompressedSize = height * width * samplesPerPixel * pixelsize;
                        byte[] uncompressedData = new byte[uncompressedSize];

                        fixed (void* dest = uncompressedData)
                        {
                            TJCS jpegColorSpace = TJCS.TJCS_DEFAULT;

                            if (Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64))
                            {
                                result = DecodeFrame_win(decoder, dataPrecision, jpegPtr, (ulong)jpegArray.Data.Length, dest,
                                            pixelFormat, out jpegColorSpace);
                            }
                            else
                            {
                                result = DecodeFrame(decoder, dataPrecision, jpegPtr, (ulong)jpegArray.Data.Length, dest,
                                            pixelFormat, out jpegColorSpace);
                            }

                            if (result != 0)
                                throw new DicomCodecException("Unable to JPEG decode pixel data");

                            // If the native side converted YCbCr/RGB to RGB, reflect that in
                            // the output photometric interpretation and planar configuration.
                            if (jpegColorSpace.Equals(TJCS.TJCS_RGB) || jpegColorSpace.Equals(TJCS.TJCS_YCbCr))
                            {
                                newPixelData.PhotometricInterpretation = PhotometricInterpretation.Rgb;
                                newPixelData.PlanarConfiguration = PlanarConfiguration.Interleaved;
                            }

                            IByteBuffer buffer;

                            if (uncompressedData.Length >= (int)NativeTranscoderManager.MemoryBufferThreshold || oldPixelData.NumberOfFrames > 1)
                                buffer = new TempFileBuffer(uncompressedData);
                            else
                                buffer = new MemoryByteBuffer(uncompressedData);

                            if (newPixelData.PlanarConfiguration == PlanarConfiguration.Planar && newPixelData.SamplesPerPixel > 1)
                            {
                                if (oldPixelData.SamplesPerPixel != 3 || oldPixelData.BitsStored > 8)
                                    throw new DicomCodecException("Planar reconfiguration only implemented for SamplesPerPixel = 3 && BitsStored <= 8");

                                buffer = PixelDataConverter.InterleavedToPlanar24(buffer);
                            }

                            newPixelData.AddFrame(buffer);
                        }
                    }
                }
                catch (DicomCodecException e)
                {
                    throw new DicomCodecException(e.Message + " => " + e.StackTrace);
                }
                catch (Exception e)
                {
                    throw new DicomCodecException(e.Message + " => " + e.StackTrace);
                }
                finally
                {
                    jpegArray?.Dispose();
                    jpegArray = null;
                }
            }

            internal override unsafe int ScanHeaderForPrecision(DicomPixelData pixelData, bool isjPEG, int frame = 0)
            {
                PinnedByteArray jpegArray = new PinnedByteArray(pixelData.GetFrame(frame).Data);

                if (!IsJpegBuffer(jpegArray.Data))
                {
                    jpegArray.Dispose();
                    throw new DicomCodecException("Not a JPEG file.");
                }

                try
                {
                    byte[] errorMessage = new byte[256];
                    int precision;
                    int result = -1;

                    byte* jpegPtr = (byte*)(void*)jpegArray.Pointer;

                    SafeCodecHandle decoder;

                    if (Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64))
                        decoder = CreateCodecHandle_win(TJINIT.TJINIT_DECOMPRESS);
                    else
                        decoder = CreateCodecHandle(TJINIT.TJINIT_DECOMPRESS);

                    using (decoder)
                    {
                        if (Platform.Current.Equals(Platform.Type.win_x64) || Platform.Current.Equals(Platform.Type.win_arm64))
                        {
                            result = Tj3DecompressHeader3_win(decoder, jpegPtr, (ulong)jpegArray.Data.Length, out precision, out int width,
                                out int height, out TJPF pixelFormat, out int samplesPerPixel);
                        }
                        else
                        {
                            result = Tj3DecompressHeader3(decoder, jpegPtr, (ulong)jpegArray.Data.Length, out precision, out int width,
                                out int height, out TJPF pixelFormat, out int samplesPerPixel);
                        }
                    }

                    if (result != 0)
                        throw new DicomCodecException("JPEG decode failed to read bitstream header.");

                    return precision;
                }
                finally
                {
                    jpegArray.Dispose();
                }
            }

            private bool IsJpegBuffer(byte[] buffer)
            {
                var magixBytesofJpeg = new byte[] { 255, 216, 255 };

                if (!magixBytesofJpeg.SequenceEqual(buffer.Take(magixBytesofJpeg.Length)))
                {
                    return false;
                }

                return true;
            }

            private byte[] TrytoFixPixelData(byte[] buffer)
            {
                if (!buffer[buffer.Length - 1].Equals(217) && !buffer[buffer.Length - 2].Equals(255))
                {
                    var newbf = new byte[buffer.Length + 2];
                    buffer.CopyTo(newbf, 0);
                    newbf[buffer.Length] = 255;
                    newbf[buffer.Length + 1] = 217;

                    return newbf;
                }
                else
                {
                    return buffer;
                }
            }
        }
    }

    public abstract class DicomJpegNativeCodec : DicomJpegCodec
    {
        public override void Encode(DicomPixelData oldPixelData, DicomPixelData newPixelData, DicomCodecParams parameters)
        {
            if (oldPixelData.NumberOfFrames == 0)
                return;

            // IJG eats the extra padding bits. Is there a better way to test for this?
            if (oldPixelData.BitsAllocated == 16 && oldPixelData.BitsStored <= 8)
            {
                // check for embedded overlays?
                newPixelData.Dataset.AddOrUpdate(DicomTag.BitsAllocated, (ushort)8);
            }

            if (parameters == null || parameters.GetType() != typeof(DicomJpegParams))
                parameters = GetDefaultParameters();

            DicomJpegParams jparams = (DicomJpegParams)parameters;
            JpegNativeCodec codec = GetCodec(oldPixelData.BitsStored, jparams);

            for (int frame = 0; frame < oldPixelData.NumberOfFrames; frame++)
            {
                codec.Encode(oldPixelData, newPixelData, jparams, frame);
            }
        }

        public override void Decode(DicomPixelData oldPixelData, DicomPixelData newPixelData, DicomCodecParams parameters)
        {
            try
            {
                if (oldPixelData.NumberOfFrames.Equals(0))
                {
                    return;
                }

                if (parameters == null || parameters.GetType() != typeof(DicomJpegParams))
                    parameters = GetDefaultParameters();

                DicomJpegParams jparams = (DicomJpegParams)parameters;
                int precision = 0;
                bool isjPEG = false;

                try
                {
                    try
                    {
                        precision = ScanJpegForBitDepth(oldPixelData); // scan header for only first frame
                    }
                    catch
                    {
                        // if the internal scanner chokes on an image, try again using native header reader by libjpeg-turbo
                        JpegCodec c = new JpegCodec(JpegMode.Baseline, 0, 0, 8);

                        try
                        {
                            precision = c.ScanHeaderForPrecision(oldPixelData, isjPEG, 0); // scan header for only first frame
                        }
                        catch (DicomCodecException e)
                        {
                            throw new DicomCodecException(e.Message);
                        }
                    }
                }
                catch (DicomCodecException e)
                {
                    // the old scanner choked on several valid images...
                    // assume the correct encoder was used and let libjpeg-turbo handle the rest
                    if (isjPEG)
                        precision = oldPixelData.BitsStored;
                    else
                        throw new DicomCodecException(e.Message);
                }

                if (newPixelData.BitsAllocated == 16 && precision <= 8)
                    newPixelData.Dataset.AddOrUpdate(DicomTag.BitsAllocated, (ushort)8);

                if (precision != newPixelData.BitsStored)
                    newPixelData.Dataset.AddOrUpdate(DicomTag.BitsStored, (ushort)precision);

                if (newPixelData.BitsStored <= 8 && precision > 8)
                    newPixelData.Dataset.AddOrUpdate(DicomTag.BitsAllocated, (ushort)16);

                var fragments = oldPixelData.Dataset.GetDicomItem<DicomFragmentSequence>(DicomTag.PixelData).Fragments;

                for (int frame = 0; frame < fragments.Count; frame++)
                {
                    if (!(fragments[frame] is EmptyBuffer))
                    {
                        try
                        {
                            var prec = ScanJpegForBitDepth(oldPixelData, frame);
                            JpegNativeCodec codec = GetCodec(prec, jparams);
                            codec.Decode(oldPixelData, newPixelData, jparams, frame);
                        }
                        catch (DicomCodecException e)
                        {
                            throw new DicomCodecException(e.Message + " => " + e.StackTrace);
                        }
                    }
                }
            }
            catch (DicomCodecException e)
            {
                throw new DicomCodecException(e.Message + " => " + e.StackTrace);
            }
        }

        private static int ScanJpegForBitDepth(DicomPixelData pixelData, int frame = 0)
        {
            DicomItem item = pixelData.Dataset.GetDicomItem<DicomItem>(DicomTag.PixelData);
            IByteBuffer buffer = item is DicomFragmentSequence fragmentSequence ? fragmentSequence.Fragments[frame] : (item as DicomElement).Buffer;
            var ms = new MemoryStream(buffer.Data);
            BinaryReader br = EndianBinaryReader.Create(ms, Endian.Big, false);

            long length = ms.Length;
            while (ms.Position < length)
            {
                ushort marker = br.ReadUInt16();
                switch (marker)
                {
                    case 0xffc0: // SOF_0: JPEG baseline
                    case 0xffc1: // SOF_1: JPEG extended sequential DCT
                    case 0xffc2: // SOF_2: JPEG progressive DCT
                    case 0xffc3: // SOF_3: JPEG lossless sequential
                    case 0xffc5: // SOF_5: differential (hierarchical) extended sequential, Huffman
                    case 0xffc6: // SOF_6: differential (hierarchical) progressive, Huffman
                    case 0xffc7: // SOF_7: differential (hierarchical) lossless, Huffman
                        ms.Seek(2, SeekOrigin.Current);
                        return (int)br.ReadByte();
                    case 0xffc8: // Reserved for JPEG extentions
                        ms.Seek(br.ReadUInt16() - 2, SeekOrigin.Current);
                        break;
                    case 0xffc9: // SOF_9: extended sequential, arithmetic
                    case 0xffca: // SOF_10: progressive, arithmetic
                    case 0xffcb: // SOF_11: lossless, arithmetic
                    case 0xffcd: // SOF_13: differential (hierarchical) extended sequential, arithmetic
                    case 0xffce: // SOF_14: differential (hierarchical) progressive, arithmetic
                    case 0xffcf: // SOF_15: differential (hierarchical) lossless, arithmetic
                        ms.Seek(2, SeekOrigin.Current);
                        return (int)br.ReadByte();
                    case 0xffc4: // DHT
                    case 0xffcc: // DAC
                        ms.Seek(br.ReadUInt16() - 2, SeekOrigin.Current);
                        break;
                    case 0xffd0: // RST m
                    case 0xffd1:
                    case 0xffd2:
                    case 0xffd3:
                    case 0xffd4:
                    case 0xffd5:
                    case 0xffd6:
                    case 0xffd7:
                    case 0xffd8: // SOI
                    case 0xffd9: // EOI
                        break;
                    case 0xffda: // SOS
                    case 0xffdb: // DQT
                    case 0xffdc: // DNL
                    case 0xffdd: // DRI
                    case 0xffde: // DHP
                    case 0xffdf: // EXP
                    case 0xffe0: // APPn
                    case 0xffe1:
                    case 0xffe2:
                    case 0xffe3:
                    case 0xffe4:
                    case 0xffe5:
                    case 0xffe6:
                    case 0xffe7:
                    case 0xffe8:
                    case 0xffe9:
                    case 0xffea:
                    case 0xffeb:
                    case 0xffec:
                    case 0xffed:
                    case 0xffee:
                    case 0xffef:
                    case 0xfff0: // JPGn
                    case 0xfff1:
                    case 0xfff2:
                    case 0xfff3:
                    case 0xfff4:
                    case 0xfff5:
                    case 0xfff6:
                    case 0xfff7:
                    case 0xfff8:
                    case 0xfff9:
                    case 0xfffa:
                    case 0xfffb:
                    case 0xfffc:
                    case 0xfffd:
                    case 0xfffe: // COM
                        ms.Seek(br.ReadUInt16() - 2, SeekOrigin.Current);
                        break;
                    case 0xff01: // TEM
                        break;
                    default:
                        int b1 = br.ReadByte();
                        int b2 = br.ReadByte();
                        if (b1 == 0xff && b2 > 2 && b2 <= 0xbf) // RES reserved markers
                        {
                            break;
                        }
                        else
                        {
                            throw new DicomCodecException("Unable to determine bit depth: JPEG syntax error at frame number => " + frame);
                        }
                }
            }
            throw new DicomCodecException("Unable to determine bit depth: no JPEG SOF marker found!");
        }

        protected virtual JpegNativeCodec GetCodec(int bits, DicomJpegParams jparams)
        {
            if (bits == 8)
                return new JpegCodec(JpegMode.Baseline, 0, 0, bits);
            else
                throw new DicomCodecException(string.Format("Unable to create JPEG Process 1 codec for bits stored == {0}", bits));
        }
    }

    public class DicomJpegProcess1Codec : DicomJpegNativeCodec
    {
        public override DicomTransferSyntax TransferSyntax
        {
            get
            {
                return DicomTransferSyntax.JPEGProcess1;
            }
        }

        protected override JpegNativeCodec GetCodec(int bits, DicomJpegParams jparams)
        {
            if (bits <= 8)
                return new JpegCodec(JpegMode.Baseline, 0, 0, bits);

            else
                throw new DicomCodecException(string.Format("Unable to create JPEG Process 1 codec for bits stored == {0}", bits));
        }
    };

    public class DicomJpegProcess4Codec : DicomJpegNativeCodec
    {
        public override DicomTransferSyntax TransferSyntax
        {
            get
            {
                return DicomTransferSyntax.JPEGProcess2_4;
            }
        }

        protected override JpegNativeCodec GetCodec(int bits, DicomJpegParams jparams)
        {
            if (bits <= 12)
                return new JpegCodec(JpegMode.Sequential, 0, 0, bits);
            else
                throw new DicomCodecException(string.Format("Unable to create JPEG Process 2_4 codec for bits stored == {0}", bits));
        }
    }

    public class DicomJpegLossless14Codec : DicomJpegNativeCodec
    {
        public override DicomTransferSyntax TransferSyntax
        {
            get
            {
                return DicomTransferSyntax.JPEGProcess14;
            }
        }

        protected override JpegNativeCodec GetCodec(int bits, DicomJpegParams jparams)
        {
            if (bits <= 16)
                return new JpegCodec(JpegMode.Lossless, jparams.Predictor, jparams.PointTransform, bits);
            else
                throw new DicomCodecException(string.Format("Unable to create JPEG Process 14 codec for bits stored == {0}", bits));
        }
    }

    public class DicomJpegLossless14SV1Codec : DicomJpegNativeCodec
    {
        public override DicomTransferSyntax TransferSyntax
        {
            get
            {
                return DicomTransferSyntax.JPEGProcess14SV1;
            }
        }

        protected override JpegNativeCodec GetCodec(int bits, DicomJpegParams jparams)
        {
            if (bits <= 16)
                return new JpegCodec(JpegMode.Lossless, 1, jparams.PointTransform, bits);
            else
                throw new DicomCodecException(string.Format("Unable to create JPEG Process 14 [SV1] codec for bits stored == {0}", bits));
        }
    }
}