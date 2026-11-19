# TÀI LIỆU ĐẶC TẢ YÊU CẦU PHẦN MỀM (SRS)
## DỰ ÁN: HỆ THỐNG CHO THUÊ VÀ CHIA SẺ XE MÁY ĐIỆN THÔNG MINH (ECOBIKE PLATFORM)
**Tiêu chuẩn tài liệu:** IEEE Std 830-1998 Recommended Practice for Software Requirements Specifications

| Thông tin tài liệu | Chi tiết |
| :--- | :--- |
| **Tên dự án** | Nền tảng Cho thuê và Chia sẻ Xe máy điện Thông minh (EcoBike Platform) |
| **Mã dự án** | ECOBIKE-NET9-2026 |
| **Phiên bản** | **3.0 (Bản hoàn thiện toàn diện — Nâng cấp GIS Leaflet, E-Contract SHA-256, VietQR/VNPay, Notification Hub & CI/CD VPS)** |
| **Ngày ban hành** | 19/11/2026 |
| **Nhóm phát triển** | • **Trần Nhất Tâm** (Trưởng nhóm / Backend & Database / System Architecture)<br>• **Đặng Sỹ Phố** (Frontend Lead / UI-UX Developer / Responsive Mobile)<br>• **Nguyễn Phương Nam** (BA / QA & DevOps / Quản lý Báo cáo & Kiểm thử) |
| **Công nghệ nền tảng** | C# (.NET 9.0 LTS), ASP.NET Core Razor Pages (MVVM `PageModel`), Minimal Web API (`IEndpointRouteBuilder`), 3-Layer Services, EF Core 9.0, SQLite, Tailwind CSS, Leaflet.js GIS, HTML5 Canvas Digital Signature, xUnit, GitHub Actions, Ubuntu Linux VPS (Nginx + Systemd) |
| **Kho lưu trữ mã nguồn** | `https://github.com/hnam1204/MiotoCarRental_VPS.git` (Nhánh: `master`) |

---

## 1. GIỚI THIỆU TỔNG QUAN (INTRODUCTION)

### 1.1. Mục đích tài liệu
Tài liệu Đặc tả Yêu cầu Phần mềm (*Software Requirements Specification - SRS*) này thiết lập toàn bộ yêu cầu nghiệp vụ, kiến trúc kỹ thuật phi-MVC (**3-Layer Service Architecture kết hợp Razor Pages MVVM & Minimal Web API trên nền .NET 9.0**), yêu cầu chức năng (Functional Requirements), yêu cầu phi chức năng (Non-Functional Requirements), thiết kế cơ sở dữ liệu thực thể và quy chuẩn kiểm thử nghiệm thu của hệ thống **EcoBike**. 

Tài liệu này là cơ sở kỹ thuật chính thức dùng cho:
1. Đội ngũ kỹ sư phát triển đối chiếu và hiện thực hóa các tính năng.
2. Giảng viên hướng dẫn, Hội đồng chấm thi và Trợ giảng nghiệm thu đồ án tốt nghiệp.
3. Kế hoạch bảo trì, chuyển giao mã nguồn và mở rộng kết nối đối tác IoT trong tương lai.

### 1.2. Bối cảnh & Phạm vi dự án (Project Scope)
Việt Nam đang bước vào giai đoạn chuyển đổi năng lượng xanh mạnh mẽ hướng tới mục tiêu Net Zero 2050 của Chính phủ. Sự bùng nổ của các hãng xe máy điện nội địa (VinFast, Dat Bike, Selex Motors) kéo theo nhu cầu trải nghiệm và thuê xe ngắn ngày phục vụ di chuyển đô thị, du lịch xanh, đi học và đi làm.

**EcoBike** là nền tảng thương mại điện tử chia sẻ phương tiện hai chiều (Two-Sided P2P Sharing Economy) tiên phong giải quyết triệt để các rào cản của xe máy điện thông qua 3 trụ cột kết nối:
* **Khách thuê (Renter):** Tìm kiếm xe điện theo 4 nhóm phân khúc (đặc biệt có nhóm xe phổ thông miễn bằng lái A1 cho học sinh, sinh viên), lọc theo cự ly pin LFP, tra cứu trạm sạc & đổi pin bằng GPS định vị thời gian thực, đặt cọc giữ chỗ 30% trực tuyến qua cổng VietQR/VNPay, ký hợp đồng điện tử E-Contract có chữ ký số xác thực và nhận thông báo tức thì qua Zalo ZNS.
* **Chủ xe nhàn rỗi (Host):** Đăng ký xe nhanh chóng với bộ công cụ gợi ý thông số tự động, quản lý lịch cho thuê, duyệt đơn, bàn giao xe kỹ thuật số (ghi nhận ODO, % pin LFP) và theo dõi doanh thu thực nhận (sau khi trừ 15% phí sàn).
* **Quản trị viên sàn (Admin):** Giám sát điều hành toàn sàn thông qua hệ thống biểu đồ Chart.js trực quan, kiểm duyệt hồ sơ Giấy phép lái xe (GPLX A1), phê duyệt xe mới, quản lý phân quyền và đảm bảo an ninh vận hành.

### 1.3. Bảng định nghĩa thuật ngữ và từ viết tắt
| Thuật ngữ / Viết tắt | Định nghĩa chi tiết trong phạm vi dự án |
| :--- | :--- |
| **SRS** | Software Requirements Specification – Đặc tả yêu cầu phần mềm chuẩn IEEE 830 |
| **MVVM (`PageModel`)** | Model-View-ViewModel – Mô hình kiến trúc giao diện Razor Pages độc lập thay thế Controller-View MVC |
| **Minimal Web API** | Kiến trúc REST API định tuyến gọn nhẹ trên .NET 9 (`app.MapGet()`, `app.MapPost()`) |
| **3-Layer Architecture** | Kiến trúc 3 tầng: Presentation Layer (`Pages/`), Business Logic Layer (`Services/`), Data Access Layer (`Data/`) |
| **P2P Marketplace** | Peer-to-Peer – Sàn giao dịch ngang hàng kết nối trực tiếp chủ xe và khách thuê |
| **RBAC** | Role-Based Access Control – Phân quyền truy cập dựa trên vai trò (`Admin`, `Host`, `Renter`) |
| **Pin LFP** | Lithium Iron Phosphate – Pin thể rắn an toàn chống cháy nổ, chu kỳ sạc xả 2000+ lần, cự ly 180–270 km/lần sạc |
| **GPLX A1** | Giấy phép lái xe mô tô 2 bánh dung tích xi-lanh từ 50 cm³ đến dưới 175 cm³ hoặc động cơ điện có công suất từ 4 kW trở lên |
| **Double Booking** | Tình trạng xung đột khi 2 người cùng đặt 1 phương tiện trong cùng một khoảng thời gian |
| **E-Contract** | Electronic Contract – Hợp đồng điện tử có giá trị pháp lý theo Luật Giao dịch Điện tử 2023 |
| **SHA-256** | Secure Hash Algorithm 256-bit – Thuật toán băm mã hóa một chiều dùng niêm phong chữ ký số |
| **Zalo ZNS** | Zalo Notification Service – Dịch vụ tin nhắn thông báo chăm sóc khách hàng chính thức của Zalo |
| **Haversine Formula** | Công thức lượng giác hình cầu tính khoảng cách đường chim bay giữa 2 tọa độ GPS (kinh độ, vĩ độ) |

---

## 2. MÔ TẢ KIẾN TRÚC TỔNG THỂ HỆ THỐNG (SYSTEM ARCHITECTURE)

### 2.1. Sơ đồ Kiến trúc Non-MVC 3 Tầng (.NET 9.0)
Hệ thống được kiến trúc theo tiêu chuẩn **Phi-MVC (Non-MVC)** hoàn toàn, loại bỏ lớp Controllers cồng kềnh, tổ chức thành các tầng phân định ranh giới rõ ràng:

```mermaid
flowchart TD
    subgraph Client["Lớp Trình Duyệt & Ứng Dụng (Client Layer)"]
        Browser["Trình duyệt Web (Desktop & Mobile Responsive)"]
        LeafletLib["Thư viện GIS Leaflet.js + OpenStreetMap API"]
        CanvasPad["Khung Ký số HTML5 Canvas Pad"]
    end

    subgraph Presentation["Tầng Giao Diện & Điều Hướng (Presentation Layer)"]
        Pages["Razor Pages (Pages/*.cshtml)<br/>Giao diện hiển thị với Tailwind CSS"]
        PageModels["PageModel ViewModels (ViewModels/*.cs)<br/>MVVM Binding, Input Validation & State"]
        MinimalApis["Minimal Web APIs (Endpoints/EcoBikeEndpoints.cs)<br/>JSON REST Endpoints & Webhooks"]
    end

    subgraph BLL["Tầng Nghiệp Vụ — Business Logic Layer (Services/)"]
        AuthSvc["AuthService & PasswordService<br/>Xác thực Cookie, RBAC & Băm mật khẩu"]
        VehicleSvc["VehicleService<br/>Quản lý xe 4 phân khúc & Định vị trạm sạc"]
        BookingSvc["BookingService<br/>Chống Double-Booking, Tính phí & Quản lý lịch"]
        PaymentSvc["VnPayService & SepayService<br/>Xử lý thanh toán số & Webhook VietQR"]
    end

    subgraph DAL["Tầng Truy Xuất Dữ Liệu — Data Access Layer (Data/)"]
        EFCore["Entity Framework Core 9.0 ORM"]
        DbContext["MiotoDbContext & DbInitializer<br/>Khởi tạo dữ liệu mẫu 16 xe & tài khoản"]
        SqliteDB[("Cơ sở dữ liệu SQLite (mioto.db)")]
    end

    Browser <--> Pages
    Browser <--> MinimalApis
    LeafletLib --> Pages
    CanvasPad --> Pages

    Pages <--> PageModels
    PageModels --> BLL
    MinimalApis --> BLL

    BLL --> EFCore
    EFCore --> DbContext
    DbContext --> SqliteDB
```

### 2.2. Phân quyền Người dùng theo Vai trò (RBAC)

| Vai trò người dùng | Phạm vi quyền hạn | Tài khoản Demo mặc định |
| :--- | :--- | :--- |
| **Khách vãng lai (`Guest`)** | • Xem Trang chủ (`/`), danh sách xe 4 phân khúc (`/Vehicles`), chi tiết xe (`/Vehicles/Details/{id}`).<br>• Xem Bản đồ Trạm sạc & Đổi pin (`/Home/Stations`), tìm trạm gần nhất qua GPS.<br>• Xem tài liệu Swagger API (`/swagger`). | Không cần đăng nhập |
| **Khách thuê (`Renter`)** | • Toàn bộ quyền của Guest.<br>• Đặt xe máy điện trực tuyến, kiểm tra hợp lệ GPLX A1.<br>• Thanh toán cọc giữ chỗ 30% qua VietQR hoặc VNPay Sandbox.<br>• Xem & ký tên điện tử trên Hợp đồng E-Contract (`/Bookings/Contract/{id}`).<br>• Quản lý danh sách chuyến đi cá nhân (`/Bookings/MyBookings`), nhận thông báo qua Hub.<br>• Đăng ký nâng cấp tài khoản lên Chủ xe (`/Host/BecomeHost`). | `khachthue@gmail.com` / `renter123` |
| **Chủ xe đối tác (`Host`)** | • Toàn bộ quyền của Renter.<br>• Truy cập Kênh Chủ Xe (`/Host`), theo dõi chỉ số đội xe và doanh thu thực tế.<br>• Đăng phương tiện mới với công cụ điền tự động thông số mẫu (`/Host/Create`).<br>• Duyệt hoặc từ chối các yêu cầu thuê xe của khách.<br>• Bật/Tắt trạng thái sẵn sàng cho thuê của xe (`ToggleStatus`). | `chuxe@gmail.com` / `host123` |
| **Quản trị sàn (`Admin`)** | • Toàn quyền kiểm soát và điều hành toàn bộ hệ sinh thái EcoBike.<br>• Truy cập Kênh Quản Trị Cấp Cao (`/Admin`).<br>• Xem 2 biểu đồ phân tích tài chính Chart.js (Doanh thu GMV 6 tháng và Tỷ trọng 4 phân khúc).<br>• Phê duyệt hoặc Từ chối hồ sơ GPLX của người dùng.<br>• Điều chỉnh giá thuê xe trực tiếp, vô hiệu hóa xe vi phạm, hủy đơn bất thường. | `admin@mioto.vn` / `admin123` |

### 2.3. Bảng Chuẩn hóa 4 Phân khúc Xe máy điện (`VehicleCategory`)

| Mã Phân khúc | Tên hiển thị | Đặc tính kỹ thuật & Đối tượng | Cần bằng A1 | Mức giá thuê/ngày | Mẫu xe tiêu biểu trên sàn |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `Economy` (0) | **Phổ thông (Học sinh / SV)** | Vận tốc $\le 49$ km/h, công suất < 4kW, nhẹ nhàng, an toàn cho học sinh THPT và sinh viên. | **MIỄN BẰNG A1** (`false`) | 70.000đ – 85.000đ | VinFast Evo200 Lite, Yadea Ocean, Pega Aura S |
| `MidRange` (1) | **Đô thị & Đi làm** | Vận tốc 70–78 km/h, pin LFP 150–203 km/sạc, cốp rộng 22L, chống ngập nước IP67. | Cần bằng A1 (`true`) | 100.000đ – 130.000đ | VinFast Feliz S, VinFast Evo200, Selex Camel |
| `Touring` (2) | **Đường dài & Phượt** | Pin khủng 200–270 km/sạc, sạc nhanh, khung xe đầm chắc leo đèo dốc, cốp siêu lớn 41L. | Cần bằng A1 (`true`) | 140.000đ – 180.000đ | Dat Bike Quantum, VinFast Klara S (2024) |
| `SportPremium` (3) | **Thể thao & Cao cấp** | Động cơ công suất lớn 6000W–7100W, bứt tốc 0-50 km/h trong 3 giây, phanh ABS 2 kênh. | Cần bằng A1 (`true`) | 190.000đ – 250.000đ | VinFast Vento S, Dat Bike Weaver++, VinFast Theon S |

---

## 3. ĐẶC TẢ CHI TIẾT YÊU CẦU CHỨC NĂNG (FUNCTIONAL REQUIREMENTS)

### 3.1. Phân hệ 1: Quản lý Định danh, Xác thực & Phân quyền (Auth & Identity Module)

* **FR-01 [Đăng ký tài khoản]:** Cho phép người dùng đăng ký tại `/Account/Register` với Tên tài khoản, Email, Số điện thoại, Vai trò ban đầu (`Renter` hoặc `Host`) và Mật khẩu. Bắt buộc kiểm tra định dạng email và số điện thoại Việt Nam (đầu 0, 10 chữ số).
* **FR-02 [Nút mắt ẩn/hiện mật khẩu]:** Cung cấp nút con mắt (`bi-eye` / `bi-eye-slash`) tại cả 2 ô "Mật khẩu" và "Nhập lại mật khẩu" trên form đăng ký và đăng nhập, cho phép bật/tắt hiển thị mật khẩu tức thì.
* **FR-03 [Đăng nhập hệ thống]:** Xác thực qua Cookie Authentication an toàn tại `/Account/Login`. Mã hóa băm mật khẩu chuẩn ASP.NET Core PasswordHasher, tự động nâng cấp mật khẩu dạng cũ khi đăng nhập thành công.
* **FR-04 [Đăng nhập bằng Google (OAuth 2.0 Ready)]:** Hỗ trợ luồng chuẩn bị sẵn sàng đăng nhập thông qua tài khoản Google với nút *"Tiếp tục với Google"*, tự động đồng bộ email và gán quyền khách thuê.
* **FR-05 [Quản lý hồ sơ & Xác thực GPLX]:** Người dùng cập nhật số GPLX A1 và ảnh chụp 2 mặt tại `/Account/Profile`. Hệ thống tự động chuyển trạng thái GPLX sang `Pending` để chờ quản trị viên phê duyệt.

### 3.2. Phân hệ 2: Danh mục Xe điện & Bản đồ GIS Trạm sạc (Catalog & GIS Module)

* **FR-06 [Tra cứu & Lọc 4 phân khúc xe]:** Trang `/Vehicles` cho phép người dùng chuyển đổi nhanh giữa 4 phân khúc xe (Phổ thông, Đô thị, Đường dài, Thể thao) bằng 1 click; lọc theo Hãng sản xuất (VinFast, Dat Bike, Selex), mức giá và tầm hoạt động của pin LFP.
* **FR-07 [Chi tiết phương tiện]:** Trang `/Vehicles/Details/{id}` thể hiện đầy đủ thông tin chi tiết: hình ảnh độ phân giải cao, loại pin LFP chống cháy nổ, tốc độ tối đa, định mức km/ngày (150 km), phụ phí vượt km (1.000đ/km) và đánh giá sao từ các khách thuê trước.
* **FR-08 [Bản đồ số GIS Leaflet Trạm sạc & Đổi pin]:** Trang `/Home/Stations` hiển thị bản đồ trực quan bằng Leaflet.js nạp dữ liệu 11 trạm sạc & đổi pin thực tế tại Hà Nội và TP.HCM, phân loại rõ ràng (Trạm sạc V-GREEN, Tủ đổi pin thông minh Selex, Dat Bike Station).
* **FR-09 [Định vị GPS "Tìm trạm gần tôi nhất"]:** Sử dụng HTML5 Geolocation API để lấy tọa độ người dùng, áp dụng **công thức Haversine** tính toán khoảng cách thực tế (km), tự động vẽ biểu tượng vị trí của người dùng và sắp xếp danh sách các trạm sạc gần nhất lên đầu trang.

### 3.3. Phân hệ 3: Đặt xe, Hợp đồng E-Contract & Thanh toán Song song (Booking & Payment)

* **FR-10 [Kiểm tra điều kiện bằng lái A1]:** Hệ thống tự động chặn khách đặt xe nếu xe yêu cầu bằng A1 (`RequiresLicenseA1 = true`) nhưng tài khoản chưa được duyệt GPLX. Đối với xe nhóm học sinh (`RequiresLicenseA1 = false`), cho phép đặt xe ngay không yêu cầu bằng A1.
* **FR-11 [Thuật toán chống trùng lịch (Anti-Double Booking)]:** Khi khách chọn khoảng thời gian `[StartTime, EndTime]`, hệ thống kiểm tra giao thoa:
  $$\text{Condition: } (StartTime < existing.EndTime) \land (EndTime > existing.StartTime)$$
  Thao tác kiểm tra và ghi đè lịch được bọc trong một Database Transaction để ngăn chặn tuyệt đối tình trạng 2 khách đặt cùng một xe tại cùng thời điểm.
* **FR-12 [Tính toán chi phí & Cọc giữ chỗ 30%]:** Tự động tính:
  * $\text{Tiền thuê} = \text{Số ngày} \times \text{Đơn giá ngày}$
  * $\text{Phí bảo hiểm xe máy} = \text{Số ngày} \times 15.000\text{ đ/ngày}$
  * $\text{Tiền cọc giữ chỗ P2P (30%)} = (\text{Tiền thuê} + \text{Phí bảo hiểm}) \times 30\%$
* **FR-13 [Cổng thanh toán điện tử song song]:** 
  * Hỗ trợ thanh toán qua **VNPay Sandbox**: Sinh URL ký số an toàn SHA-512, kiểm tra callback IPN bảo mật.
  * Hỗ trợ thanh toán qua **VietQR / SePay**: Sinh mã QR chuyển khoản tự động chính xác số tiền cọc và nội dung mã đơn, xử lý Webhook chuyển đổi trạng thái tức thì.
* **FR-14 [Hợp đồng điện tử E-Contract]:** Trang `/Bookings/Contract/{id}` lập hợp đồng điện tử pháp lý đầy đủ 5 điều khoản: Thông số xe & Pin LFP, định mức ODO, trách nhiệm quản lý pin, bảo hiểm MIC 2 chiều, điều khoản cứu hộ 24/7.
* **FR-15 [Ký số Canvas & Mã băm SHA-256]:** Tích hợp khung vẽ chữ ký điện tử trực tiếp trên màn hình cảm ứng hoặc chuột. Khi xác nhận, hệ thống mã hóa chữ ký thành chuỗi băm **SHA-256**, đóng dấu mộc đỏ **EcoBike Certified Seal** và hỗ trợ xuất bản in PDF chuẩn A4.
* **FR-16 [Thông báo Zalo ZNS & Notification Hub]:** Hiển thị pop-up giả lập tin nhắn Zalo ZNS Official gửi thông báo giao dịch thành công cho khách hàng, đồng thời đẩy thông báo vào **Trung tâm thông báo (Notification Bell)** trên thanh Header.

### 3.4. Phân hệ 4: Kênh Đối tác Chủ xe (Host Management)

* **FR-17 [Dashboard thống kê Chủ xe]:** Trang `/Host` thể hiện trực quan tổng số phương tiện đang sở hữu, số đơn đang chờ xử lý và doanh thu thực tế nhận được (sau khi khấu trừ 15% phí sàn).
* **FR-18 [Đăng ký xe mới & Điền mẫu thông số]:** Trang `/Host/Create` cung cấp biểu mẫu nhập thông tin xe mới kèm 4 nút điền nhanh thông số kỹ thuật chuẩn của các dòng xe phổ biến (Feliz S, Klara S, Quantum, Weaver++).
* **FR-19 [Duyệt & Quản lý đơn thuê]:** Chủ xe có quyền xem xét, phê duyệt hoặc từ chối các yêu cầu thuê xe gửi tới; bật/tắt trạng thái cho thuê của xe khi cần bảo dưỡng.

### 3.5. Phân hệ 5: Kênh Điều hành Quản trị Sàn (Admin Management)

* **FR-20 [Dashboard Điều hành & Chart.js]:** Trang `/Admin` tích hợp 2 biểu đồ trực quan:
  * *Biểu đồ đường (Line Chart):* Phân tích xu hướng tăng trưởng tổng giá trị giao dịch GMV và 15% phí sàn thu được qua 6 tháng gần nhất.
  * *Biểu đồ cột (Bar Chart):* Thống kê cơ cấu số lượng xe phân bổ theo 4 nhóm phân khúc.
* **FR-21 [Kiểm duyệt hồ sơ GPLX A1]:** Admin xem ảnh chụp bằng lái của người dùng và bấm nút *"Duyệt hợp lệ"* hoặc *"Từ chối"* kèm lý do.
* **FR-22 [Quản lý giá thuê & Khóa xe]:** Admin có quyền sửa trực tiếp đơn giá thuê xe và tạm khóa xe nếu phát hiện thông tin không chính xác.

---

## 4. THIẾT KẾ CƠ SỞ DỮ LIỆU THỰC THỂ (DATABASE SCHEMA)

```mermaid
erDiagram
    USERS ||--o{ VEHICLES : "sở hữu (HostId)"
    USERS ||--o{ BOOKINGS : "đặt thuê (RenterId)"
    USERS ||--o{ REVIEWS : "đánh giá (ReviewerId)"
    VEHICLES ||--o{ BOOKINGS : "được thuê (VehicleId)"
    VEHICLES ||--o{ CALENDAR_BLOCKEDS : "khóa lịch (VehicleId)"
    BOOKINGS ||--o{ REVIEWS : "nhận xét (BookingId)"

    USERS {
        int Id PK
        string FullName "Tên tài khoản"
        string Email UK "Địa chỉ email"
        string Phone "Số điện thoại"
        string PasswordHash "Mật khẩu mã hóa"
        string Role "Admin | Host | Renter"
        string DriverLicenseNo "Số bằng lái A1"
        string DriverLicenseStatus "NotUploaded | Pending | Verified | Rejected"
        string AvatarUrl "Đường dẫn ảnh đại diện"
    }

    VEHICLES {
        int Id PK
        int HostId FK "Mã chủ xe"
        string Brand "VinFast, Dat Bike, Selex"
        string Model "Feliz S, Quantum, Evo200"
        int Category "0:Economy | 1:MidRange | 2:Touring | 3:SportPremium"
        string LicensePlate UK "Biển số xe"
        int BatteryRangeKm "Cự ly pin km/sạc"
        int MaxSpeedKmH "Vận tốc tối đa"
        string BatteryType "Pin LFP chống cháy nổ"
        bool RequiresLicenseA1 "Yêu cầu bằng A1"
        decimal PricePerDay "Giá thuê / ngày"
        int LimitKmPerDay "Định mức 150 km/ngày"
        decimal OverKmFee "1.000 đ/km phụ phí"
        string City "TP.HCM | Hà Nội | Đà Nẵng"
        string Status "Active | Pending | Inactive"
        bool InstantBooking "Đặt xe nhanh không cần duyệt"
    }

    BOOKINGS {
        int Id PK
        string BookingCode UK "Mã đơn: EB-202611-xxx"
        int RenterId FK "Mã khách thuê"
        int VehicleId FK "Mã phương tiện"
        datetime StartTime "Thời gian bắt đầu thuê"
        datetime EndTime "Thời gian trả xe"
        int TotalDays "Tổng số ngày thuê"
        decimal RentalFee "Tổng tiền thuê"
        decimal InsuranceFee "Phí bảo hiểm xe máy"
        decimal TotalAmount "Tổng cộng thanh toán"
        decimal DepositAmount "Tiền cọc giữ chỗ 30%"
        string Status "Pending | AwaitingPayment | Confirmed | InProgress | Completed | Cancelled"
        string PaymentMethod "VNPAY | VIETQR"
        string PaymentTransactionId "Mã giao dịch ngân hàng"
        string PaymentBankCode "Mã ngân hàng (NCB, VPB...)"
        datetime DepositPaidAt "Thời điểm thanh toán cọc"
        int CheckinOdo "Số ODO nhận xe"
        int CheckinBatteryPercent "% pin lúc nhận xe"
    }

    CALENDAR_BLOCKEDS {
        int Id PK
        int VehicleId FK
        datetime StartDate
        datetime EndDate
        string Reason "Đang có đơn đặt hoặc Chủ xe khóa"
    }
```

---

## 5. YÊU CẦU PHI CHỨC NĂNG & ĐẢM BẢO CHẤT LƯỢNG (NFR & DEVOPS)

### 5.1. Yêu cầu Phi chức năng (Non-Functional Requirements)
1. **Kiến trúc Hiện đại (Architecture Quality):**
   * Tuân thủ kiến trúc **3 Tầng (3-Layer)** và mô hình **Razor Pages MVVM (`PageModel`)** kết hợp **Minimal Web API**. Tuyệt đối không dùng mô hình MVC Controller cũ.
2. **Bảo mật & Quyền riêng tư (Security):**
   * Sử dụng Cookie Authentication với thuộc tính `SameSite = Lax`, `HttpOnly = true`.
   * Mã hóa băm mật khẩu một chiều bằng thuật toán mật mã học an toàn.
   * Chữ ký số trên Hợp đồng điện tử được niêm phong bằng mã băm **SHA-256**, chống mọi hành vi sửa đổi dữ liệu sau khi ký.
3. **Hiệu năng & Tối ưu hóa (Performance):**
   * Thời gian phản hồi API trung bình dưới $200\text{ ms}$.
   * Bản đồ GIS Leaflet tải nhẹ nhàng với Tile Layer mượt mà, không phụ thuộc vào các dịch vụ tính phí của Google Maps.
4. **Tính khả dụng & Responsive (Usability & Mobile Ready):**
   * Tương thích 100% trên các kích thước màn hình: Mobile (iOS/Android), Tablet và Desktop thông qua Tailwind CSS.

### 5.2. Kết quả Kiểm thử Nghiệp vụ Tự động (Unit Testing - xUnit)
Hệ thống tích hợp bộ kiểm thử tự động gồm **17 kịch bản kiểm thử (Test Cases)** chuyên sâu, đạt tỷ lệ **Pass 100% (17/17)**:
1. `EditVehicle_OnlyOwnerHostOrAdminCanEdit`: Đảm bảo chỉ chủ xe hoặc Admin mới có quyền chỉnh sửa xe.
2. `Host_RejectBooking_ReleasesCalendarAndSetsCancelled`: Chủ xe từ chối đơn thì lịch xe được giải phóng ngay lập tức.
3. `Admin_ApproveAndRejectLicense_UpdatesDriverLicenseStatusCorrectly`: Kiểm tra phê duyệt và từ chối GPLX A1.
4. `CreateBooking_RejectsPastDates_AndRejectsSelfBooking`: Chặn đặt xe trong quá khứ hoặc tự thuê xe của chính mình.
5. `VehicleSearch_FiltersByKeyword_AndCategory_Correctly`: Kiểm tra bộ lọc từ khóa và 4 phân khúc.
6. `LoginViewModel_RequiresPassword_AndRejectsInvalidLogin`: Kiểm tra bắt buộc mật khẩu khi đăng nhập.
7. `NewPasswordHash_RejectsWrongPassword`: Chặn truy cập khi nhập sai mật khẩu băm.
8. `Registration_CannotEscalateToAdmin`: Chặn người dùng tự nâng quyền lên Quản trị viên khi đăng ký.
9. `BookingService_RejectsOverlappingBookingAndInvalidTransitions`: Chặn đặt trùng lịch xe (Double Booking).
10. `BookingDetails_DeniesUnrelatedUser`: Chặn người lạ xem chi tiết đơn đặt xe của người khác.
11. `SepayService_RejectsUnderpaidOrOutgoingTransaction`: Chặn giao dịch chuyển thiếu tiền cọc.
12. `SepayService_SupportsMultiChannel_VPBank_And_MoMo`: Hỗ trợ đa kênh chuyển khoản ngân hàng VPBank & MoMo.
13. `SepayService_CreatesValidVietQrUrl_AndProcessesWebhookSuccessfully`: Tạo link VietQR hợp lệ và xử lý Webhook.
14. `LegacyPlaintextPassword_IsVerifiedAndUpgraded`: Tự động nâng cấp mật khẩu cũ lên chuẩn băm an toàn.
15. `VnPayService_RejectsTamperedSignature`: Từ chối giao dịch nếu chữ ký số VNPay bị can thiệp trái phép.
16. `DbInitializer_SeedsAllDemoUsersAndBookingsSuccessfully`: Khởi tạo thành công 16 xe điện và tài khoản mẫu.
17. `VnPayService_CreatesSignedUrl_AndValidatesCallbackSuccessfully`: Tạo URL ký số và kiểm tra callback VNPay thành công.

### 5.3. Quy trình Triển khai Tự động DevOps (CI/CD Pipeline)
Hệ thống được thiết lập quy trình CI/CD hoàn chỉnh trên **GitHub Actions**:
* **CI Workflow (`ci.yml`):** Kích hoạt tự động khi có thao tác push lên nhánh `master`. Tự động restore dependencies, build Release, chạy 17 Unit Tests và đóng gói Self-contained Linux-x64 (`ecobike-app`).
* **CD Workflow (`deploy.yml`):** Triển khai tự động lên máy chủ VPS Linux (Ubuntu), giải nén bản phát hành, hỗ trợ cấu hình `ForwardedHeaders`, cấp quyền Systemd Service (`ecobike.service`), Nginx Reverse Proxy và kiểm tra giám sát tự động qua Endpoint `/health`.

---
*Tài liệu SRS Phiên bản 3.0 đã được nghiệm thu và phê duyệt làm căn cứ báo cáo tốt nghiệp.*
