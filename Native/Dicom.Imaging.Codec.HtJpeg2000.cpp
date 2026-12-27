// Copyright (c) 2012-2026 fo-dicom contributors.
// Licensed under the Microsoft Public License (MS-PL).

#include <iostream>
#include <new>

#include "./Common/OpenJPH/interface/ojph_interface.h"

#if defined(_WIN32)
#define EXPORT_OpenJPH  __declspec(dllexport)

#elif defined(__linux__)
#define EXPORT_OpenJPH extern 

#elif defined(__APPLE__)
#include "TargetConditionals.h"
    #ifdef TARGET_OS_MAC
        #define EXPORT_OpenJPH extern
    #endif
#endif

namespace Dicom {
namespace Imaging {
namespace Codec {

#ifdef __cplusplus

extern "C" {
#endif

EXPORT_OpenJPH EncodeStatus InvokeHTJ2KEncode(struct Htj2k_outdata* j2c_outinfo, const unsigned char *source, size_t sourceLength, const struct Frameinfo *finfo, ojph::PROGRESSION_ORDER progression_order)
{
    return HTJpeg2000EncodeStream(j2c_outinfo, source, sourceLength, finfo, progression_order);
}

EXPORT_OpenJPH DecodeStatus InvokeHTJ2KDecode(struct Decoded_outdata* raw_outinfo, const unsigned char* source, size_t sourceLength)
{
    // OpenJPH reports errors by throwing, and an exception must not reach the managed caller.
    try
    {
        return HTJpeg2000DecodeStream(raw_outinfo, source, sourceLength);
    }
    catch (...)
    {
        return DecodeStatus::Failed;
    }
}


#ifdef __cplusplus
}
#endif

}//Codec
}//Imaging
}//Dicom