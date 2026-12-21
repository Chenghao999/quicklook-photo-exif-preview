using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class ChineseTraditionalTests
{
    [Theory]
    [InlineData("拍摄参数", "拍攝參數")]
    [InlineData("快门速度", "快門速度")]
    [InlineData("曝光补偿", "曝光補償")]
    [InlineData("焦距", "焦距")]
    [InlineData("镜头制造商", "鏡頭製造商")]
    [InlineData("强制闪光", "強制閃光")]
    [InlineData("已闪光，未检测到回光", "已閃光，未偵測到回光")]
    [InlineData("中央重点平均测光", "中央重點平均測光")]
    [InlineData("多重测光（评价测光）", "多重測光（評價測光）")]
    [InlineData("点测光", "點測光")]
    [InlineData("未校准", "未校準")]
    [InlineData("自定义处理", "自訂處理")]
    [InlineData("数字化时间", "數位化時間")]
    [InlineData("全部 EXIF 标签", "全部 EXIF 標籤")]
    [InlineData("隐藏信息 (I)", "隱藏資訊 (I)")]
    [InlineData("显示信息 (I)", "顯示資訊 (I)")]
    [InlineData("置顶", "置頂")]
    [InlineData("已置顶", "已置頂")]
    [InlineData("软件 / 固件", "軟體 / 韌體")]
    [InlineData("图像与文件", "影像與檔案")]
    [InlineData("文件大小", "檔案大小")]
    [InlineData("文件修改时间", "檔案修改時間")]
    [InlineData("原始文件解码", "原始檔案解碼")]
    [InlineData("用户注释", "使用者註解")]
    [InlineData("相机所有者", "相機擁有者")]
    [InlineData("机身序列号", "機身序號")]
    [InlineData("获取主图像失败", "取得主影像失敗")]
    [InlineData("HEIF 图像尺寸无效或过大", "HEIF 影像尺寸無效或過大")]
    [InlineData("系统 WIC / RAW 扩展（回退）", "系統 WIC / RAW 擴充功能（回退）")]
    [InlineData("无法生成预览", "無法產生預覽")]
    [InlineData("libde265 创建解码器失败", "libde265 建立解碼器失敗")]
    [InlineData("libheif 返回空像素平面", "libheif 傳回空像素平面")]
    [InlineData("曝光程序", "曝光程式")]
    [InlineData("LibRaw 缩略图", "LibRaw 縮略圖")]
    [InlineData("LibRaw 传感器解码", "LibRaw 感光元件解碼")]
    [InlineData("无法加载 libheif 依赖 ", "無法載入 libheif 依賴 ")]
    [InlineData(" · 预览尺寸", " · 預覽尺寸")]
    [InlineData("16-bit 线性 DNG", "16-bit 線性 DNG")]
    public void ConvertsUiStrings(string simplified, string expected)
    {
        Assert.Equal(expected, ChineseTraditional.FromSimplified(simplified));
    }

    [Theory]
    [InlineData("libheif 初始化失败：", "libheif 初始化失敗：")]
    [InlineData("（仅支持 Windows x64）", "（僅支援 Windows x64）")]
    public void ConvertsSegmentsInsideLongerMessages(string simplified, string expected)
    {
        // Messages are assembled from concatenated literals; every literal goes through Pick separately.
        Assert.Equal(expected, ChineseTraditional.FromSimplified(simplified));
    }

    [Fact]
    public void ConvertsFullHeifErrorMessage()
    {
        const string zh = "系统无法解码这个 HEIF/HEIC 文件（缺少 HEIF 图像扩展 / HEVC 视频扩展），并且插件内置的 libheif 不可用。";
        const string expected = "系統無法解碼這個 HEIF/HEIC 檔案（缺少 HEIF 影像擴充功能 / HEVC 視訊擴充功能），並且外掛程式內建的 libheif 不可用。";
        Assert.Equal(expected, ChineseTraditional.FromSimplified(zh));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("EXIF")]
    [InlineData("ISO 100")]
    [InlineData("QuickLook.Plugin.PhotoExifPreview")]
    public void PassesThroughNullOrAscii(string text)
    {
        Assert.Equal(text, ChineseTraditional.FromSimplified(text));
    }

    [Fact]
    public void LocalizedPickSelectsVariant()
    {
        Assert.Equal("快门速度", Localized.Pick(UiLanguage.Chinese, "快门速度", "Shutter speed"));
        Assert.Equal("快門速度", Localized.Pick(UiLanguage.ChineseTraditional, "快门速度", "Shutter speed"));
        Assert.Equal("Shutter speed", Localized.Pick(UiLanguage.English, "快门速度", "Shutter speed"));
    }
}
