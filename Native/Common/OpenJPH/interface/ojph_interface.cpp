#include <iostream>
#include <new>
#include <algorithm>
#include <climits>

#include "ojph_interface.h"
#include "encoded_buffer.h"

#include <vector>

using namespace ojph;
using namespace std;

EncodeStatus HTJpeg2000EncodeStream(Htj2k_outdata *j2c_outinfo, const unsigned char *source, size_t sourceLength, const struct Frameinfo *finfo, ojph::PROGRESSION_ORDER progression_order)
{
    size_t decompositions_ = 5;
    bool request_tlm_marker_ = true;
    bool set_tilepart_divisions_at_components_ = false;
    bool set_tilepart_divisions_at_resolutions_ = true;
    float quantizationStep_ = -1.0f;

    vector<Ipoint> downSamples_;
    Ipoint imageOffset_;
    Isize tileSize_;
    Ipoint tileOffset_;
    Isize blockDimensions_ = Isize(64, 64);

    downSamples_.resize(finfo->componentCount);
    for (int c = 0; c < finfo->componentCount; ++c)
    {
        downSamples_[c].x = 1;
        downSamples_[c].y = 1;
    }

    encoded_buffer encoder;
    encoder.open();

    // Setup image size parameters
    codestream codestream;
    param_siz siz = codestream.access_siz();
    siz.set_image_extent(point(finfo->width, finfo->height));
    ui8 num_comps = finfo->componentCount;

    siz.set_num_components(num_comps);

    for (int c = 0; c < num_comps; ++c)
    {
        siz.set_component(c, point(downSamples_[c].x, downSamples_[c].y), finfo->bitsPerSample, finfo->isSigned);
    }

    siz.set_image_offset(point(imageOffset_.x, imageOffset_.y));
    siz.set_tile_size(ojph::size(tileSize_.width, tileSize_.height));
    siz.set_tile_offset(point(tileOffset_.x, tileOffset_.y));

    // Setup encoding parameters
    ojph::param_cod cod = codestream.access_cod();
    cod.set_num_decomposition((ui32)decompositions_);
    cod.set_block_dims(blockDimensions_.width, blockDimensions_.height);

    const char *progOrders[] = {"LRCP", "RLCP", "RPCL", "PCRL", "CPRL"};
    switch (progression_order)
    {
        case ojph::PROGRESSION_ORDER::OJPH_PO_LRCP:
            cod.set_progression_order(progOrders[0]);
            break;
        case ojph::PROGRESSION_ORDER::OJPH_PO_RLCP:
            cod.set_progression_order(progOrders[1]);
            break;
        case ojph::PROGRESSION_ORDER::OJPH_PO_RPCL:
            cod.set_progression_order(progOrders[2]);
            break;
        case ojph::PROGRESSION_ORDER::OJPH_PO_PCRL:
            cod.set_progression_order(progOrders[3]);
            break;
        case ojph::PROGRESSION_ORDER::OJPH_PO_CPRL:
            cod.set_progression_order(progOrders[4]);
            break;
        default:
            break;
    }

    cod.set_color_transform(finfo->isUsingColorTransform);
    bool lossless = finfo->isReversible;

    cod.set_reversible(lossless);
    if (!lossless)
    {
        codestream.access_qcd().set_irrev_quant(quantizationStep_);
    }

    codestream.set_tilepart_divisions(set_tilepart_divisions_at_resolutions_, set_tilepart_divisions_at_components_);
    codestream.request_tlm_marker(request_tlm_marker_);
    codestream.set_planar(finfo->isUsingColorTransform == false);

    codestream.write_headers(&encoder);

    // Encode the image
    const ui8 bytesPerPixel = finfo->bitsPerSample / 8;
    ui32 next_comp;
    line_buf *cur_line = codestream.exchange(NULL, next_comp);

    siz = codestream.access_siz();
    ui32 height = siz.get_image_extent().y - siz.get_image_offset().y;

    for (size_t y = 0; y < height; y++)
    {
        for (size_t c = 0; c < siz.get_num_components(); c++)
        {
            int *dp = cur_line->i32;

            if (finfo->bitsPerSample <= 8)
            {
                uint8_t *pIn = (uint8_t *)(source + (y * finfo->width * bytesPerPixel * siz.get_num_components()) + c);
                for (size_t x = 0; x < finfo->width; x++)
                {
                    *dp++ = *pIn;
                    pIn += siz.get_num_components();
                }
            }
            else
            {
                if (finfo->isSigned)
                {
                    int16_t *pIn = (int16_t *)(source + (y * finfo->width * bytesPerPixel));
                    for (size_t x = 0; x < finfo->width; x++)
                    {
                        *dp++ = *pIn++;
                    }
                }
                else
                {
                    uint16_t *pIn = (uint16_t *)(source + (y * finfo->width * bytesPerPixel));
                    for (size_t x = 0; x < finfo->width; x++)
                    {
                        *dp++ = *pIn++;
                    }
                }
            }

            cur_line = codestream.exchange(cur_line, next_comp);
        }
    }

    codestream.flush();
    EncodeStatus status;

    if (encoder.getBuffer().size() < sourceLength)
    {
        j2c_outinfo->size_outbuffer = encoder.getBuffer().size();
        memcpy(j2c_outinfo->j2c_buffer, encoder.getBuffer().data(), sizeof(unsigned char) * j2c_outinfo->size_outbuffer);
        status = EncodeStatus::Success;
    }
    else
    {
        status = EncodeStatus::Failed;
    }

    // cleanup
    codestream.close();
    encoder.close();

    return status;
}

// Remembers whether the decoder was still looking for data at the end of the source. That does not happen
// in a complete codestream, because the decoder stops at the EOC marker.
class tracked_infile : public ojph::mem_infile
{
public:
    size_t read(void *ptr, size_t size) override
    {
        const size_t bytesRead = mem_infile::read(ptr, size);
        exhausted |= bytesRead < size;
        return bytesRead;
    }

    bool eof() override
    {
        const bool atEnd = mem_infile::eof();
        exhausted |= atEnd;
        return atEnd;
    }

    bool exhausted{false};
};

// Walks the tile-parts from the first SOT marker. Returns true only if every declared tile-part of every
// tile is there in full, so that only the EOC marker is missing.
static bool hasAllTileParts(const unsigned char *source, size_t sourceLength, size_t position, size_t tileCount)
{
    const size_t sotSegmentLength = 12;
    vector<int> received(tileCount, 0);
    vector<int> expected(tileCount, 1); // for a tile whose tile-part count is never declared

    while (sourceLength - position >= sotSegmentLength && source[position] == 0xFF && source[position + 1] == 0x90)
    {
        const unsigned char *sot = source + position;
        const size_t tileIndex = ((size_t)sot[4] << 8) | sot[5];
        const size_t tilePartLength = ((size_t)sot[6] << 24) | ((size_t)sot[7] << 16) | ((size_t)sot[8] << 8) | sot[9];
        const int tilePartCount = sot[11]; // 0 if not declared here

        if (tileIndex >= tileCount || tilePartLength < sotSegmentLength || tilePartLength > sourceLength - position)
            return false;

        received[tileIndex]++;
        expected[tileIndex] = std::max(expected[tileIndex], tilePartCount);
        position += tilePartLength;
    }

    // One byte can be left: the DICOM padding or the first half of the EOC marker.
    if (sourceLength - position > 1)
        return false;

    for (size_t i = 0; i < tileCount; i++)
    {
        if (received[i] < expected[i])
            return false;
    }

    return true;
}

DecodeStatus HTJpeg2000DecodeStream(Decoded_outdata *raw_outinfo, const unsigned char *source, size_t sourceLength)
{
    ojph::codestream codestream;
    tracked_infile mem_file;
    mem_file.open((ui8 *)source, sourceLength);

    // read headers
    codestream.enable_resilience();
    codestream.read_headers(&mem_file);
    const size_t firstTilePart = (size_t)mem_file.tell() - 2; // the SOT marker has been read already

    // getting and setting decoding parameters
    Frameinfo frameInfo;
    param_siz siz = codestream.access_siz();
    frameInfo.width = siz.get_image_extent().x - siz.get_image_offset().x;
    frameInfo.height = siz.get_image_extent().y - siz.get_image_offset().y;
    frameInfo.componentCount = siz.get_num_components();
    frameInfo.bitsPerSample = siz.get_bit_depth(0);
    frameInfo.isSigned = siz.is_signed(0);

    Ipoint imageOffset;
    imageOffset.x = siz.get_image_offset().x;
    imageOffset.y = siz.get_image_offset().y;

    Isize tileSize;
    tileSize.width = siz.get_tile_size().w;
    tileSize.height = siz.get_tile_size().h;

    Ipoint tileOffset;
    tileOffset.x = siz.get_tile_offset().x;
    tileOffset.y = siz.get_tile_offset().y;

    param_cod cod = codestream.access_cod();
    size_t numDecompositions = cod.get_num_decompositions();
    bool isReversible = cod.is_reversible();
    int progressionOrder = cod.get_progression_order();

    Isize blockDimensions;
    blockDimensions.width = cod.get_block_dims().w;
    blockDimensions.height = cod.get_block_dims().h;

    int numLayers_ = cod.get_num_layers();
    frameInfo.isUsingColorTransform = cod.is_using_color_transform();

    // calculate the resolution at the requested decomposition level and allocate destination buffer
    int decompositionLevel = 0;
    Isize sizeAtDecompositionLevel(frameInfo.width, frameInfo.height);

    const size_t bytesPerPixel = (frameInfo.bitsPerSample + 8 - 1) / 8;
    const size_t destinationSize = sizeAtDecompositionLevel.width * sizeAtDecompositionLevel.height * frameInfo.componentCount * bytesPerPixel;
    vector<uint8_t> decoded_buffer;
    decoded_buffer.resize(destinationSize);

    // set the level to read to and reconstruction level to the specified decompositionLevel
    codestream.restrict_input_resolution(decompositionLevel, decompositionLevel);

    if (frameInfo.componentCount == 1)
    {
        codestream.set_planar(true);
    }
    else
    {
        if (frameInfo.isUsingColorTransform)
        {
            codestream.set_planar(false);
        }
        else
        {
            codestream.set_planar(true);
        }
    }
    codestream.create();

    // In resilient mode the library decodes whatever is there and only logs that the codestream ended early.
    if (mem_file.exhausted)
    {
        const size_t tilesX = ojph_div_ceil(siz.get_image_extent().x - tileOffset.x, tileSize.width);
        const size_t tilesY = ojph_div_ceil(siz.get_image_extent().y - tileOffset.y, tileSize.height);

        if (!hasAllTileParts(source, sourceLength, firstTilePart, tilesX * tilesY))
            return DecodeStatus::Truncated;
    }

    // Extract the data line by line
    ui32 comp_num;
    for (uint32_t y = 0; y < sizeAtDecompositionLevel.height; y++)
    {
        size_t lineStart = y * sizeAtDecompositionLevel.width * frameInfo.componentCount * bytesPerPixel;
        if (frameInfo.componentCount == 1)
        {
            line_buf *line = codestream.pull(comp_num);
            if (frameInfo.bitsPerSample <= 8)
            {
                unsigned char *pOut = (unsigned char *)&(decoded_buffer)[lineStart];
                for (size_t x = 0; x < sizeAtDecompositionLevel.width; x++)
                {
                    int val = line->i32[x];
                    pOut[x] = std::max(0, std::min(val, UCHAR_MAX));
                }
            }
            else
            {
                if (frameInfo.isSigned)
                {
                    short *pOut = (short *)&(decoded_buffer)[lineStart];
                    for (size_t x = 0; x < sizeAtDecompositionLevel.width; x++)
                    {
                        int val = line->i32[x];
                        pOut[x] = std::max(SHRT_MIN, std::min(val, SHRT_MAX));
                    }
                }
                else
                {
                    unsigned short *pOut = (unsigned short *)&(decoded_buffer)[lineStart];
                    for (size_t x = 0; x < sizeAtDecompositionLevel.width; x++)
                    {
                        int val = line->i32[x];
                        pOut[x] = std::max(0, std::min(val, USHRT_MAX));
                    }
                }
            }
        }
        else
        {
            for (int c = 0; c < frameInfo.componentCount; c++)
            {
                line_buf *line = codestream.pull(comp_num);
                if (frameInfo.bitsPerSample <= 8)
                {
                    uint8_t *pOut = &(decoded_buffer)[lineStart] + c;
                    for (size_t x = 0; x < sizeAtDecompositionLevel.width; x++)
                    {
                        int val = line->i32[x];
                        pOut[x * frameInfo.componentCount] = std::max(0, std::min(val, UCHAR_MAX));
                    }
                }
                else
                {
                    if (frameInfo.isSigned)
                    {
                        short *pOut = (short *)&(decoded_buffer)[lineStart] + c;
                        for (size_t x = 0; x < sizeAtDecompositionLevel.width; x++)
                        {
                            int val = line->i32[x];
                            pOut[x * frameInfo.componentCount] = std::max(SHRT_MIN, std::min(val, SHRT_MAX));
                        }
                    }
                    else
                    {
                        unsigned short *pOut = (unsigned short *)&(decoded_buffer)[lineStart] + c;
                        for (size_t x = 0; x < sizeAtDecompositionLevel.width; x++)
                        {
                            int val = line->i32[x];
                            pOut[x * frameInfo.componentCount] = std::max(0, std::min(val, USHRT_MAX));
                        }
                    }
                }
            }
        }
    }

    raw_outinfo->size_outbuffer = destinationSize;
    memcpy(raw_outinfo->raw_buffer, decoded_buffer.data(), sizeof(unsigned char) * raw_outinfo->size_outbuffer);

    codestream.close();
    decoded_buffer.clear();

    return DecodeStatus::Success;
}