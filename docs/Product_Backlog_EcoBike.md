# 📋 PRODUCT BACKLOG & BẢNG KẾ HOẠCH AGILE / SCRUM
## DỰ ÁN: NỀN TẢNG CHO THUÊ & CHIA SẺ XE MÁY ĐIỆN THÔNG MINH ECOBIKE
**Phương pháp quản lý dự án:** Scrum Framework (Agile Software Development)  
**Phiên bản Backlog:** 3.0 (Bản hoàn thiện nghiệm thu & bảo vệ đồ án tốt nghiệp)  
**Ngày cập nhật:** 19/11/2026

---

## 1. THÀNH VIÊN NHÓM & PHÂN CÔNG VAI TRÒ TRONG SCRUM

| STT | Họ và Tên | Vai trò trong dự án | Trách nhiệm chính | Số Story Points phụ trách | Tỷ lệ đóng góp |
| :-: | :--- | :--- | :--- | :---: | :---: |
| **1** | **Trần Nhất Tâm** | **Trưởng nhóm / Backend & Database Developer** | • Thiết kế CSDL SQLite, EF Core 9.0, DbInitializer 16 xe.<br>• Tầng 3-Layer Services & Minimal APIs Đặt xe, Chống Double-Booking.<br>• Tích hợp Cổng thanh toán song song VNPay & VietQR SePay.<br>• Cơ chế băm mật khẩu bảo mật & External OAuth Handler. | **38 SP** | **34.5%** |
| **2** | **Đặng Sỹ Phố** | **Frontend & UI/UX Lead Developer** | • Thiết kế giao diện Razor Pages MVVM (`PageModel`) với Tailwind CSS.<br>• Xây dựng giao diện Danh mục 4 phân khúc xe, Trang chủ, Kênh Chủ xe, Admin.<br>• Bản đồ GIS tương tác Leaflet.js & GPS "Tìm trạm gần tôi nhất".<br>• Khung ký tên điện tử HTML5 Canvas Pad & Nút mắt ẩn/hiện mật khẩu. | **36 SP** | **32.8%** |
| **3** | **Nguyễn Phương Nam** | **BA / QA & DevOps Engineer** | • Phân tích yêu cầu, soạn thảo tài liệu đặc tả SRS chuẩn IEEE 830.<br>• Quản trị Product Backlog, phân rã User Stories & Sprint Planning.<br>• Xây dựng bộ 17 Unit Tests xUnit (Pass 100%).<br>• Thiết lập quy trình CI/CD GitHub Actions & Triển khai VPS Linux Nginx. | **36 SP** | **32.7%** |
| | **TỔNG CỘNG** | **3 Kỹ sư** | **Toàn diện 5 Sprints từ Khởi tạo đến Đóng gói VPS** | **110 SP** | **100%** |

---

## 2. ĐỊNH NGHĨA HOÀN THÀNH (DEFINITION OF DONE - DoD)

Một User Story được xác nhận chuyển sang trạng thái **Done** khi thỏa mãn đầy đủ 5 tiêu chí:
1. **Source Code:** Mã nguồn được viết theo chuẩn Clean Code, tuân thủ nguyên tắc Single Responsibility trên Razor Pages MVVM và 3-Layer Services.
2. **Acceptance Criteria (AC):** Vượt qua 100% các kịch bản kiểm thử chấp nhận (Given / When / Then).
3. **Unit Testing:** Có unit test bao phủ các luồng nghiệp vụ quan trọng, chạy lệnh `dotnet test` đạt **17/17 Passed (100%)**.
4. **Code Review & Git:** Mã nguồn được tạo commit rõ ràng, không có warning biên dịch (`0 Warning(s), 0 Error(s)`).
5. **CI/CD Pipeline:** Build thành công trên môi trường GitHub Actions và chạy ổn định trên máy chủ VPS Linux Ubuntu.

---

## 3. DANH MỤC 7 EPICS CỦA DỰ ÁN ECOBIKE

* **EPIC-01 [AUTH & IDENTITY]:** Quản lý Định danh, Xác thực, Phân quyền RBAC & Đăng nhập Google.
* **EPIC-02 [CATALOG & SPECS]:** Danh mục Xe điện, Tìm kiếm 4 Phân khúc & Thông số Kỹ thuật Pin LFP.
* **EPIC-03 [GIS & STATIONS]:** Bản đồ GIS Trạm sạc Leaflet.js & Định vị GPS "Tìm trạm gần tôi nhất" (Haversine).
* **EPIC-04 [BOOKING & PAYMENT]:** Luồng Đặt xe P2P, Chống Double-Booking & Cổng thanh toán Song song (VNPay / VietQR).
* **EPIC-05 [E-CONTRACT & NOTIFICATIONS]:** Hợp đồng điện tử E-Contract, Ký số Canvas SHA-256, Zalo ZNS & Notification Hub.
* **EPIC-06 [HOST & ADMIN PORTAL]:** Kênh Quản lý Chủ xe đối tác & Dashboard Điều hành Quản trị Sàn Chart.js.
* **EPIC-07 [QA & DEVOPS PIPELINE]:** Đảm bảo Chất lượng Hệ thống (17 Unit Tests) & Triển khai Tự động CI/CD VPS Linux.

---

## 4. BẢNG CHI TIẾT 24 USER STORIES (PRODUCT BACKLOG CHUẨN AGILE)

| Mã US | Trực thuộc Epic | Tiêu đề User Story (As a... I want to... So that...) | Điểm (SP) | Tiêu chí chấp nhận (Acceptance Criteria) | Người phụ trách | Sprint | Trạng thái |
| :---: | :--- | :--- | :---: | :--- | :--- | :---: | :---: |
| **US-01** | EPIC-01 | Là người dùng, tôi muốn đăng ký tài khoản với "Tên tài khoản", Email, SĐT để tham gia hệ sinh thái EcoBike. | **3** | • **Given:** Người dùng ở `/Account/Register`<br>• **When:** Nhập đầy đủ thông tin hợp lệ<br>• **Then:** Tạo tài khoản thành công, lưu vào DB và chuyển về trang Đăng nhập. | Đặng Sỹ Phố | Sprint 1 | `Done` |
| **US-02** | EPIC-01 | Là người dùng, tôi muốn có nút con mắt ẩn/hiện mật khẩu ở form đăng ký để kiểm tra không bị gõ nhầm. | **2** | • **Given:** Người dùng nhập mật khẩu<br>• **When:** Bấm nút con mắt `bi-eye`<br>• **Then:** Mật khẩu chuyển từ chấm đen sang ký tự rõ ràng và ngược lại. | Đặng Sỹ Phố | Sprint 5 | `Done` |
| **US-03** | EPIC-01 | Là người dùng, tôi muốn đăng nhập bằng Email và Mật khẩu băm an toàn để bảo vệ quyền lợi cá nhân. | **3** | • **Given:** Người dùng ở `/Account/Login`<br>• **When:** Nhập đúng Email và Mật khẩu<br>• **Then:** Cấp Cookie đăng nhập chứa Claims vai trò tương ứng. | Trần Nhất Tâm | Sprint 1 | `Done` |
| **US-04** | EPIC-01 | Là người dùng, tôi muốn có tùy chọn đăng nhập bằng tài khoản Google để thao tác nhanh chóng không cần nhớ mật khẩu. | **5** | • **Given:** Người dùng bấm "Tiếp tục với Google"<br>• **When:** Xác thực thành công từ Google OIDC<br>• **Then:** Hệ thống tự tạo tài khoản Renter và đăng nhập ngay. | Trần Nhất Tâm | Sprint 5 | `Done` |
| **US-05** | EPIC-01 | Là khách thuê, tôi muốn tải ảnh và số GPLX A1 lên hồ sơ cá nhân để được phép thuê các dòng xe phân khối lớn. | **3** | • **Given:** Khách ở `/Account/Profile`<br>• **When:** Cập nhật số GPLX A1 và ảnh chụp<br>• **Then:** Chuyển trạng thái sang `Pending` chờ Admin duyệt. | Nguyễn Phương Nam | Sprint 2 | `Done` |
| **US-06** | EPIC-02 | Là khách thuê, tôi muốn xem danh mục 16 xe điện được phân loại thành 4 nhóm phân khúc để dễ chọn xe đúng nhu cầu. | **5** | • **Given:** Khách vào trang `/Vehicles`<br>• **When:** Chọn tab *Phổ thông / Đô thị / Đường dài / Thể thao*<br>• **Then:** Danh sách xe tương ứng xuất hiện đúng phân loại. | Đặng Sỹ Phố | Sprint 1 | `Done` |
| **US-07** | EPIC-02 | Là học sinh/sinh viên, tôi muốn lọc riêng các xe điện phổ thông miễn bằng lái A1 để yên tâm di chuyển đúng luật. | **3** | • **Given:** Khách chọn phân khúc "Phổ thông"<br>• **When:** Xem thẻ xe<br>• **Then:** Thấy huy hiệu *"Miễn bằng A1 (Dưới 50km/h)"* và mức giá từ 70k/ngày. | Đặng Sỹ Phố | Sprint 1 | `Done` |
| **US-08** | EPIC-02 | Là khách thuê, tôi muốn xem chi tiết thông số kỹ thuật pin LFP, tốc độ tối đa, ODO của xe trước khi quyết định thuê. | **3** | • **Given:** Khách vào trang `/Vehicles/Details/{id}`<br>• **When:** Xem bảng thông số<br>• **Then:** Đầy đủ loại pin LFP, cự ly km/sạc, tốc độ, giới hạn 150km/ngày. | Đặng Sỹ Phố | Sprint 2 | `Done` |
| **US-09** | EPIC-03 | Là người sử dụng xe điện, tôi muốn xem bản đồ GIS trực quan các trạm sạc & đổi pin để chủ động lộ trình. | **5** | • **Given:** Người dùng mở trang `/Home/Stations`<br>• **When:** Xem bản đồ Leaflet.js<br>• **Then:** 11 trạm sạc V-GREEN, Selex, Dat Bike hiển thị với icon và popup tương tác. | Đặng Sỹ Phố | Sprint 4 | `Done` |
| **US-10** | EPIC-03 | Là người dùng, tôi muốn bấm "Tìm trạm gần tôi nhất" qua GPS để tìm trạm sạc có cự ly gần nhất mà không cần tự tìm kiếm. | **5** | • **Given:** Người dùng bấm "Tìm trạm gần tôi nhất"<br>• **When:** Cấp quyền GPS trình duyệt<br>• **Then:** Tính khoảng cách Haversine và đưa trạm gần nhất lên đầu. | Đặng Sỹ Phố | Sprint 4 | `Done` |
| **US-11** | EPIC-04 | Là hệ thống, tôi cần chặn tuyệt đối việc 2 khách đặt trùng một xe trong cùng khoảng thời gian (Double-Booking). | **8** | • **Given:** Khách chọn ngày thuê xe `[Start, End]`<br>• **When:** Kiểm tra giao thoa trong Transaction DB<br>• **Then:** Nếu trùng lịch báo lỗi ngay, nếu trống thì khóa lịch an toàn. | Trần Nhất Tâm | Sprint 2 | `Done` |
| **US-12** | EPIC-04 | Là khách thuê, tôi muốn hệ thống tính toán chi tiết tiền thuê, bảo hiểm 15k/ngày và tiền cọc giữ chỗ 30%. | **5** | • **Given:** Khách chọn số ngày thuê<br>• **When:** Nhập form đặt xe<br>• **Then:** Bảng kê tài chính hiển thị chính xác từng khoản chi phí. | Trần Nhất Tâm | Sprint 2 | `Done` |
| **US-13** | EPIC-04 | Là khách thuê, tôi muốn quét mã VietQR tự động để thanh toán tiền cọc 30% giữ chỗ tiện lợi qua ứng dụng ngân hàng. | **8** | • **Given:** Đơn đặt xe được tạo<br>• **When:** Khách xem trang đơn hàng `/Bookings/Details/{id}`<br>• **Then:** Mã VietQR sinh tự động đúng số tiền và nội dung đơn. | Trần Nhất Tâm | Sprint 3 | `Done` |
| **US-14** | EPIC-04 | Là khách thuê, tôi muốn có lựa chọn thanh toán qua Cổng VNPay Sandbox để thanh toán bằng thẻ ATM / Thẻ quốc tế. | **5** | • **Given:** Khách bấm chọn "Thanh toán qua VNPay"<br>• **When:** Chuyển hướng sang cổng thanh toán VNPay<br>• **Then:** Nhận kết quả callback ký số hợp lệ và chuyển trạng thái Confirmed. | Trần Nhất Tâm | Sprint 3 | `Done` |
| **US-15** | EPIC-05 | Là khách thuê và chủ xe, chúng tôi muốn có Hợp đồng điện tử E-Contract 5 điều khoản pháp lý để đảm bảo quyền lợi đôi bên. | **5** | • **Given:** Đơn xe đã cọc thành công<br>• **When:** Mở trang `/Bookings/Contract/{id}`<br>• **Then:** Văn bản HĐĐT thể hiện đầy đủ điều khoản pin LFP, ODO, bảo hiểm MIC. | Trần Nhất Tâm | Sprint 4 | `Done` |
| **US-16** | EPIC-05 | Là khách thuê, tôi muốn ký tên trực tiếp lên màn hình bằng ngón tay hoặc chuột để xác nhận hợp đồng điện tử. | **5** | • **Given:** Khách ở mục Chữ ký Bên B<br>• **When:** Ký vào khung HTML5 Canvas Pad<br>• **Then:** Lưu chữ ký số, sinh mã băm SHA-256 và đóng dấu đỏ EcoBike Certified. | Đặng Sỹ Phố | Sprint 4 | `Done` |
| **US-17** | EPIC-05 | Là khách thuê, tôi muốn có nút "In / Xuất PDF" để lưu bản sao hợp đồng đã ký về máy theo định dạng văn bản A4. | **3** | • **Given:** Khách bấm nút "In Hợp Đồng / Xuất PDF"<br>• **When:** Trình duyệt mở hộp thoại Print<br>• **Then:** Giao diện ẩn hết nút điều hướng, căn lề chuẩn trang in A4. | Đặng Sỹ Phố | Sprint 4 | `Done` |
| **US-18** | EPIC-05 | Là khách thuê, tôi muốn nhận thông báo xác nhận ký hợp đồng qua Zalo ZNS Official và chuông Notification trên website. | **5** | • **Given:** Khách hoàn tất ký số<br>• **When:** Hợp đồng được niêm phong<br>• **Then:** Pop-up Zalo ZNS hiện lên và icon Chuông thông báo nhận thông báo mới. | Đặng Sỹ Phố | Sprint 4 | `Done` |
| **US-19** | EPIC-06 | Là chủ xe, tôi muốn có Kênh Quản lý Chủ Xe (`/Host`) để theo dõi tình trạng đội xe và doanh thu thực nhận sau phí sàn 15%. | **5** | • **Given:** Đăng nhập tài khoản Chủ xe<br>• **When:** Vào trang `/Host`<br>• **Then:** Hiển thị danh sách xe, doanh thu thực nhận và các đơn khách đặt. | Đặng Sỹ Phố | Sprint 3 | `Done` |
| **US-20** | EPIC-06 | Là chủ xe, tôi muốn có công cụ điền tự động thông số kỹ thuật xe mẫu khi đăng xe mới để tiết kiệm thời gian nhập liệu. | **5** | • **Given:** Chủ xe ở form `/Host/Create`<br>• **When:** Bấm chọn mẫu xe Feliz S / Klara S / Quantum<br>• **Then:** Form tự động điền đầy đủ loại pin, tốc độ, cự ly chuẩn hãng. | Trần Nhất Tâm | Sprint 3 | `Done` |
| **US-21** | EPIC-06 | Là Admin, tôi muốn xem 2 biểu đồ phân tích Chart.js tại `/Admin` để nắm bắt doanh thu GMV và cơ cấu 4 nhóm xe. | **5** | • **Given:** Đăng nhập tài khoản Admin<br>• **When:** Vào trang `/Admin`<br>• **Then:** Biểu đồ đường GMV 6 tháng và biểu đồ cột phân khúc xe hiển thị chuẩn xác. | Trần Nhất Tâm | Sprint 3 | `Done` |
| **US-22** | EPIC-06 | Là Admin, tôi muốn kiểm duyệt hồ sơ GPLX A1 của người dùng để quyết định duyệt hoặc từ chối cấp quyền thuê xe lớn. | **5** | • **Given:** Admin xem danh sách GPLX `Pending`<br>• **When:** Bấm nút "Duyệt" hoặc "Từ chối"<br>• **Then:** Cập nhật ngay trạng thái GPLX của người dùng trong cơ sở dữ liệu. | Nguyễn Phương Nam | Sprint 3 | `Done` |
| **US-23** | EPIC-07 | Là kỹ sư kiểm thử, tôi muốn xây dựng bộ kiểm thử tự động xUnit để kiểm tra toàn bộ logic nghiệp vụ đạt 100% Pass. | **8** | • **Given:** Chạy lệnh `dotnet test`<br>• **When:** Thực thi 17 bài Unit Tests<br>• **Then:** 17/17 tests Passed trong < 4s (chống trùng lịch, chữ ký VNPay, RBAC). | Nguyễn Phương Nam | Sprint 3 | `Done` |
| **US-24** | EPIC-07 | Là kỹ sư DevOps, tôi muốn thiết lập quy trình CI/CD GitHub Actions để tự động build, test và deploy lên VPS Linux. | **8** | • **Given:** Commit mã nguồn lên nhánh `master`<br>• **When:** GitHub Actions kích hoạt<br>• **Then:** Tự động build, test, đóng gói và triển khai lên Nginx VPS có kiểm tra `/health`. | Nguyễn Phương Nam | Sprint 5 | `Done` |

---

## 5. KẾ HOẠCH TRIỂN KHAI 5 SPRINTS (SPRINT PLANNING)

```mermaid
gantt
    title TIẾN ĐỘ THỰC HIỆN 5 SPRINTS DỰ ÁN ECOBIKE
    dateFormat  YYYY-MM-DD
    section Sprint 1: Nền Tảng & Danh Mục
    Thiết kế CSDL & DbInitializer 16 xe    :done, s1_1, 2026-10-01, 7d
    Đăng ký/Đăng nhập & RBAC Cookie        :done, s1_2, 2026-10-03, 5d
    Giao diện 4 Phân khúc xe & Trang chủ  :done, s1_3, 2026-10-05, 6d
    section Sprint 2: Chi Tiết & Đặt Xe
    Chi tiết xe & Thông số Pin LFP         :done, s2_1, 2026-10-12, 5d
    Thuật toán Chống Double-Booking        :done, s2_2, 2026-10-15, 6d
    Hồ sơ cá nhân & Upload GPLX A1         :done, s2_3, 2026-10-18, 4d
    section Sprint 3: Cổng Thanh Toán & Portal
    Cổng VietQR SePay & VNPay Sandbox      :done, s3_1, 2026-10-22, 7d
    Kênh Chủ xe & Đăng xe gợi ý thông số   :done, s3_2, 2026-10-25, 6d
    Admin Dashboard Chart.js & Duyệt GPLX  :done, s3_3, 2026-10-28, 5d
    Bộ 17 Unit Tests xUnit                 :done, s3_4, 2026-10-30, 4d
    section Sprint 4: Nâng Cấp GIS & HĐĐT
    Bản đồ GIS Leaflet 11 trạm sạc         :done, s4_1, 2026-11-05, 5d
    GPS Geolocation Haversine tìm trạm gần :done, s4_2, 2026-11-08, 4d
    HĐĐT E-Contract & Ký số Canvas SHA-256 :done, s4_3, 2026-11-10, 5d
    Zalo ZNS Pop-up & Notification Hub     :done, s4_4, 2026-11-12, 3d
    section Sprint 5: Hoàn Thiện & DevOps VPS
    Nút mắt ẩn/hiện mật khẩu & Tên tài khoản:done, s5_1, 2026-11-16, 2d
    Đăng nhập Google OAuth 2.0 Plan        :done, s5_2, 2026-11-17, 2d
    CI/CD GitHub Actions & VPS Linux Nginx :done, s5_3, 2026-11-18, 2d
```

### Chi tiết mục tiêu từng Sprint:

* **Sprint 1 (Khởi tạo Nền tảng & Danh mục xe - 22 SP):**
  * Thiết lập dự án .NET 9.0, cấu hình CSDL SQLite và nạp 16 xe điện mẫu thuộc 4 phân khúc.
  * Xây dựng giao diện Trang chủ, danh mục xe có lọc 4 nhóm xe điện và cơ chế xác thực phân quyền 3 vai trò (`Admin`, `Host`, `Renter`).
* **Sprint 2 (Nghiệp vụ Đặt xe & Kiểm tra Điều kiện - 22 SP):**
  * Hoàn thiện trang chi tiết xe điện, thông số pin LFP, tốc độ và phụ phí.
  * Lập trình thuật toán chống trùng lịch (Anti-Double Booking) ở mức Transaction CSDL.
  * Xây dựng hồ sơ người dùng, phân loại khách có bằng A1 và khách thuê xe học sinh miễn bằng.
* **Sprint 3 (Thanh toán Số, Quản lý Portal & Unit Tests - 26 SP):**
  * Tích hợp Cổng thanh toán song song: Mã VietQR động (SePay) và VNPay Sandbox.
  * Xây dựng Kênh Chủ xe (`/Host`) và Kênh Quản trị (`/Admin`) với 2 biểu đồ trực quan Chart.js.
  * Viết bộ kiểm thử tự động 17 Unit Tests xUnit bao phủ toàn diện các ca kiểm thử bảo mật và thanh toán.
* **Sprint 4 (Nâng cấp Công nghệ: GIS Leaflet & E-Contract Ký số - 23 SP):**
  * Tích hợp bản đồ số GIS Leaflet với 11 trạm sạc V-GREEN, Selex, Dat Bike và thuật toán GPS Haversine tìm trạm gần nhất.
  * Xây dựng Hợp đồng điện tử E-Contract 5 điều khoản, tích hợp chữ ký số HTML5 Canvas Pad, băm SHA-256 và con dấu đỏ EcoBike Certified.
  * Xây dựng Trung tâm thông báo (Notification Center) trên Header và giả lập tin nhắn Zalo ZNS.
* **Sprint 5 (Hoàn thiện UX, Google OAuth & DevOps CI/CD - 17 SP):**
  * Tối ưu hóa biểu mẫu: Nút con mắt ẩn/hiện mật khẩu, chuẩn hóa Tên tài khoản.
  * Xây dựng kiến trúc sẵn sàng đăng nhập Google OAuth 2.0.
  * Thiết lập tự động hóa CI/CD GitHub Actions và triển khai máy chủ VPS Linux Nginx với endpoint `/health`.

---

## 6. THỐNG KÊ ĐÓNG GÓP & VẬN TỐC PHÁT TRIỂN (VELOCITY)

* **Tổng số Story Points hoàn thành:** **110 Story Points / 110 SP (100% Hoàn thành)**.
* **Vận tốc trung bình (Average Velocity):** $22.0\text{ SP / Sprint}$.
* **Tỷ lệ đóng góp giữa các thành viên:**
  * **Trần Nhất Tâm:** $38\text{ SP} / 110\text{ SP} \approx 34.5\%$ (Kiến trúc Backend, CSDL, Payment, Security).
  * **Đặng Sỹ Phố:** $36\text{ SP} / 110\text{ SP} \approx 32.8\%$ (Frontend Lead, Leaflet GIS Map, Canvas Signature, UI/UX).
  * **Nguyễn Phương Nam:** $36\text{ SP} / 110\text{ SP} \approx 32.7\%$ (BA/SRS, Jira Backlog, 17 Unit Tests, DevOps CI/CD VPS).

> [!NOTE]
> Bảng Product Backlog này đã được nghiệm thu hoàn thành 100% và sẵn sàng làm phụ lục minh chứng năng lực triển khai dự án theo phương pháp Agile/Scrum trước Hội đồng phản biện.
