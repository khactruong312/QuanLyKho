using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Một mục trong hướng dẫn. Id là neo trên đường dẫn (#nhap-kho) và là tên nhánh nội dung trong _Topic.cshtml.</summary>
public sealed record GuideTopic(string Id, string Title);

public sealed record GuideSection(string Id, string Title, string Lead, IReadOnlyList<GuideTopic> Topics);

/// <summary>Dữ liệu cho _Topic.cshtml: nội dung một mục có thể khác nhau theo bản đang xem.</summary>
public sealed record GuideTopicContent(string Audience, string TopicId);

/// <summary>
/// Bản hướng dẫn cho một vai trò. Mục lục, tiêu đề và thứ tự đều lấy từ đây; nội dung từng mục
/// nằm trong Views/Guide/_Topic.cshtml. Thêm mục mới: thêm vào đây rồi thêm nhánh cùng Id ở _Topic.
/// </summary>
public sealed record GuidePage(string Audience, IReadOnlyList<string> Audiences)
{
    public IReadOnlyList<GuideSection> Sections => Audience switch
    {
        AppRoles.Admin => [Start, AdminSetup, AdminDaily, Trouble],
        AppRoles.ThuKho => [Start, WarehouseStock, WarehouseTools, Trouble],
        _ => [Start, EmployeeSupplies, Trouble]
    };

    private static readonly GuideSection Start = new("bat-dau", "Bắt đầu",
        "Đăng nhập, tìm chức năng và giữ an toàn cho tài khoản.",
        [new("dang-nhap", "Đăng nhập"), new("doi-mat-khau", "Đổi mật khẩu"),
         new("menu", "Tìm chức năng trên menu"), new("chuong-thong-bao", "Xem thông báo"), new("dang-xuat", "Đăng xuất")]);

    private static readonly GuideSection EmployeeSupplies = new("vat-tu", "Tra cứu và xin cấp vật tư",
        "Xem kho còn hàng gì, gửi yêu cầu khi cần dùng và theo dõi đến lúc nhận hàng.",
        [new("tra-cuu", "Tra cứu sản phẩm"), new("gui-yeu-cau", "Gửi yêu cầu cấp phát"),
         new("theo-doi-yeu-cau", "Theo dõi yêu cầu")]);

    private static readonly GuideSection WarehouseStock = new("nhap-xuat", "Nhập, xuất và theo dõi tồn kho",
        "Việc hằng ngày của Thủ kho. Đọc kỹ mục đầu tiên trước khi lập phiếu.",
        [new("can-nho", "Cần nhớ trước khi lập phiếu"), new("nhap-kho", "Nhập kho"), new("xuat-kho", "Xuất kho cho bộ phận"),
         new("xuat-theo-yeu-cau", "Xuất kho theo yêu cầu cấp phát"), new("chuyen-kho", "Chuyển kho"),
         new("tra-hang", "Bộ phận trả lại, trả nhà cung cấp"),
         new("ton-kho", "Xem tồn kho và thẻ kho"), new("dat-hang", "Hàng cần đặt mua"),
         new("phieu-sai", "Phiếu đã xác nhận bị sai")]);

    private static readonly GuideSection WarehouseTools = new("kiem-ke-va-ma", "Kiểm kê, quét mã và báo cáo",
        "Đếm lại hàng thật, dùng máy quét, in tem và lấy số liệu cuối kỳ.",
        [new("kiem-ke", "Kiểm kê kho"), new("quet-ma", "Quét mã và in tem"),
         new("san-pham", "Sản phẩm và nhà cung cấp"), new("bao-cao", "Báo cáo nhập – xuất – tồn"),
         new("tieu-hao", "Báo cáo tiêu hao theo bộ phận"), new("xuat-excel", "Lấy danh sách ra Excel")]);

    private static readonly GuideSection AdminSetup = new("chuan-bi", "Chuẩn bị trước khi dùng",
        "Làm một lần khi bắt đầu, sau đó chỉ cập nhật khi có thay đổi.",
        [new("thu-tu", "Thứ tự nhập dữ liệu ban đầu"), new("nhap-excel", "Nhập sản phẩm và tồn đầu kỳ từ Excel"),
         new("nguoi-dung", "Tạo và quản lý tài khoản"), new("phan-quyen", "Phân quyền cho vai trò")]);

    private static readonly GuideSection AdminDaily = new("duyet", "Duyệt và giám sát",
        "Những việc chỉ quản trị viên làm được.",
        [new("duyet-yeu-cau", "Duyệt yêu cầu cấp phát"), new("duyet-kiem-ke", "Duyệt phiếu kiểm kê"),
         new("huy-phieu", "Hủy phiếu nhập, xuất đã xác nhận"), new("tieu-hao", "Báo cáo tiêu hao theo bộ phận"), new("chot-so", "Chốt sổ tháng"), new("nhat-ky", "Nhật ký hoạt động"), new("sao-luu", "Theo dõi sao lưu")]);

    private static readonly GuideSection Trouble = new("su-co", "Khi gặp sự cố",
        "Cách xử lý các tình huống hay gặp. Không tự xử lý được thì báo quản trị viên.",
        [new("khong-dang-nhap", "Không đăng nhập được"), new("thong-bao", "Thông báo thường gặp")]);
}
