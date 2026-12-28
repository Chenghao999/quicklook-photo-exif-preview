// raw23_bridge.dll — minimal C ABI over the LibRaw 202611 snapshot's C++ API.
//
// Built together with the official LibRaw 202611 snapshot source (commit
// a9a14b1970d1, version string 0.23.0-Snapshot202611) by
// .github/workflows/raw23.yml. The snapshot's ABI is not compatible with the
// LibRaw 0.21 wrapper (Sdcb.LibRaw) used elsewhere in the plugin, so this
// bridge exposes only what PhotoExifPreview.Core.Raw23Decoder needs:
// Sony ARW6 (Alpha 7 V compressed RAW 2 / HQ) and Nikon High Efficiency /
// High Efficiency★ NEF sensor decoding at half size.
//
// Output pixels: 16-bit RGB (little-endian, 3 channels), linear, camera white
// balanced (use_camera_wb=1), gamma 1.0, output_color=0 (raw camera RGB).
// The managed decoder converts them to sRGB with imgdata.color.cam_xyz.

#include "libraw/libraw.h"

#include <cstring>
#include <memory>

#define RAW23_API extern "C" __declspec(dllexport)

struct Raw23Frame
{
    int width, height, left, top, flip;
    int crop_left, crop_top, crop_width, crop_height;
    int cols, rows;
    float gains[4];
    float xyz[4][3];
};

RAW23_API const char *raw23_version(void) noexcept
{
    try
    {
        return LibRaw::version();
    }
    catch (...)
    {
        return "unknown";
    }
}

RAW23_API void *raw23_open(const wchar_t *path, int sony, int half, Raw23Frame *frame) noexcept
{
    try
    {
        if (!path || !frame)
            return nullptr;

        std::unique_ptr<LibRaw> raw(new LibRaw());
        if (raw->open_file(path) != LIBRAW_SUCCESS)
            return nullptr;

        // Only handle the two formats this bridge was added for; everything else
        // goes back to the bundled LibRaw 0.21 / WIC layers.
        const char *decoder = raw->unpack_function_name();
        const char *expected = sony ? "sony_arw6_load_raw()" : "nikon_he_load_raw()";
        if (!decoder || std::strcmp(decoder, expected) != 0)
            return nullptr;

        const libraw_image_sizes_t &sizes = raw->imgdata.sizes;
        if (!sizes.width || !sizes.height || raw->imgdata.idata.colors != 3)
            return nullptr;
        if ((size_t)sizes.raw_width * (size_t)sizes.raw_height > 120000000u)
            return nullptr;

        if (raw->unpack() != LIBRAW_SUCCESS || raw->error_count() != 0)
            return nullptr;

        std::memset(frame, 0, sizeof(*frame));
        frame->width = sizes.width;
        frame->height = sizes.height;
        frame->left = sizes.left_margin;
        frame->top = sizes.top_margin;
        frame->flip = sizes.flip;
        const libraw_raw_inset_crop_t &crop = sizes.raw_inset_crops[0];
        frame->crop_left = crop.cleft;
        frame->crop_top = crop.ctop;
        frame->crop_width = crop.cwidth;
        frame->crop_height = crop.cheight;
        std::memcpy(frame->gains, raw->imgdata.color.cam_mul, sizeof(frame->gains));
        std::memcpy(frame->xyz, raw->imgdata.color.cam_xyz, sizeof(frame->xyz));

        libraw_output_params_t &p = raw->imgdata.params;
        p.output_color = 0;      // raw camera RGB, no colour conversion (done in C#)
        p.output_bps = 16;
        p.no_auto_bright = 1;
        p.use_camera_wb = 1;
        p.gamm[0] = 1.0;         // linear
        p.gamm[1] = 1.0;
        p.half_size = half ? 1 : 0;
        p.highlight = 2;

        if (raw->dcraw_process() != LIBRAW_SUCCESS || raw->error_count() != 0)
            return nullptr;

        int cols = 0, rows = 0, colors = 0, bits = 0;
        raw->get_mem_image_format(&cols, &rows, &colors, &bits);
        if (colors != 3 || bits != 16 || cols <= 0 || rows <= 0)
            return nullptr;
        if ((long long)cols * rows * 6 > 0x7fffffffLL)
            return nullptr;

        frame->cols = cols;
        frame->rows = rows;
        return raw.release();
    }
    catch (...)
    {
        return nullptr;
    }
}

RAW23_API int raw23_pixels(void *handle, void *dest, size_t bytes) noexcept
{
    try
    {
        if (!handle || !dest)
            return -1;
        LibRaw *raw = static_cast<LibRaw *>(handle);
        int cols = 0, rows = 0, colors = 0, bits = 0;
        raw->get_mem_image_format(&cols, &rows, &colors, &bits);
        if (colors != 3 || bits != 16 || cols <= 0 || rows <= 0)
            return -1;
        if (bytes != (size_t)cols * (size_t)rows * 6)
            return -1;
        return raw->copy_mem_image(dest, cols * 6, 0) == 0 ? 0 : -1;
    }
    catch (...)
    {
        return -1;
    }
}

RAW23_API void raw23_close(void *handle) noexcept
{
    try
    {
        delete static_cast<LibRaw *>(handle);
    }
    catch (...)
    {
    }
}
