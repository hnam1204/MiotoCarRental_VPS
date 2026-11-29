import React, { useEffect, useState } from 'react';
import {
  fetchVehicles,
  fetchSystemStats,
  fetchCoupons,
  fetchStations,
  calculateBookingQuote,
  getStoredToken,
  setStoredToken,
  requestApiToken
} from './api/ecobikeApi';
import Navbar from './components/Navbar';
import VehicleCard from './components/VehicleCard';
import BookingModal from './components/BookingModal';

const CATEGORIES = [
  { id: '', label: 'Tất cả dòng xe', badge: 'Toàn sàn' },
  { id: '0', label: 'Học sinh / SV (<50km/h)', badge: 'Miễn bằng A1' },
  { id: '1', label: 'Tầm trung / Đi phố', badge: '100-120k/ngày' },
  { id: '2', label: 'Đi phượt / Pin trâu', badge: '200-270km/sạc' },
  { id: '3', label: 'Thể thao / Cao cấp', badge: 'ABS 2 kênh' }
];

export default function App() {
  const [token, setToken] = useState(() => getStoredToken());
  const [tokenInput, setTokenInput] = useState(() => getStoredToken());
  const [authEmail, setAuthEmail] = useState('khachthue@gmail.com');
  const [authPassword, setAuthPassword] = useState('renter123');
  const [authMsg, setAuthMsg] = useState('');
  const [authError, setAuthError] = useState('');

  const [vehicles, setVehicles] = useState([]);
  const [stats, setStats] = useState(null);
  const [coupons, setCoupons] = useState([]);
  const [stations, setStations] = useState([]);
  const [loading, setLoading] = useState(false);

  const [category, setCategory] = useState('');
  const [city, setCity] = useState('');
  const [search, setSearch] = useState('');
  const [selectedVehicle, setSelectedVehicle] = useState(null);

  useEffect(() => {
    if (!token) {
      setVehicles([]);
      setStats(null);
      setCoupons([]);
      setStations([]);
      return;
    }

    setAuthError('');
    Promise.all([fetchSystemStats(), fetchCoupons(), fetchStations()])
      .then(([statsData, couponsData, stationsData]) => {
        setStats(statsData);
        setCoupons(Array.isArray(couponsData) ? couponsData : []);
        setStations(Array.isArray(stationsData) ? stationsData : []);
      })
      .catch((err) => {
        if (err.code === 'UNAUTHORIZED') {
          setAuthError('Bearer Token hết hạn hoặc không hợp lệ. Vui lòng tạo lại Token.');
        }
      });
  }, [token]);

  useEffect(() => {
    if (!token) {
      setLoading(false);
      return;
    }
    setLoading(true);
    fetchVehicles({ category, city, search })
      .then((data) => {
        setVehicles(Array.isArray(data) ? data : []);
        setAuthError('');
      })
      .catch((err) => {
        setVehicles([]);
        setAuthError(err.message || 'Chưa xác thực Bearer Token.');
      })
      .finally(() => setLoading(false));
  }, [token, category, city, search]);

  const handleApplyToken = (e) => {
    e.preventDefault();
    const cleaned = tokenInput.replace(/^Bearer\s+/i, '').trim();
    if (!cleaned) {
      setAuthError('Vui lòng dán chuỗi JWT Bearer Token vào ô.');
      return;
    }
    setStoredToken(cleaned);
    setTokenInput(cleaned);
    setToken(cleaned);
    setAuthMsg('Đã lưu Bearer Token và mở khóa kết nối API!');
    setAuthError('');
  };

  const handleGenerateToken = async (e) => {
    e.preventDefault();
    setAuthError('');
    setAuthMsg('');
    try {
      const res = await requestApiToken(authEmail, authPassword);
      setTokenInput(res.accessToken);
      setToken(res.accessToken);
      setAuthMsg(`Đã cấp JWT Token cho ${res.user?.fullName || authEmail}!`);
    } catch (err) {
      setAuthError(err.message || 'Không thể lấy Token.');
    }
  };

  const handleClearToken = () => {
    setStoredToken('');
    setTokenInput('');
    setToken('');
    setVehicles([]);
    setStats(null);
    setAuthMsg('Đã xóa Bearer Token. API đã trở về trạng thái khóa bảo mật.');
  };

  return (
    <div className="min-h-screen flex flex-col bg-slate-50">
      <Navbar stats={stats} />

      <main className="max-w-7xl mx-auto w-full px-4 sm:px-6 py-8 space-y-6">
        {/* Khung Xác thực JWT Bearer Token */}
        <section className="bg-slate-900 text-white rounded-3xl p-5 sm:p-6 shadow-md space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <span className={`px-2.5 py-1 rounded-full text-xs font-bold ${token ? 'bg-emerald-500/20 text-emerald-300 border border-emerald-500/40' : 'bg-amber-500/20 text-amber-300 border border-amber-500/40'}`}>
                {token ? 'Đã mở khóa Bearer Token' : 'Yêu cầu nhập Bearer Token'}
              </span>
              <span className="text-xs text-slate-300">
                Toàn bộ endpoint <code>/api/*</code> yêu cầu xác thực <code>Authorization: Bearer &lt;JWT&gt;</code>
              </span>
            </div>
            <a href="/swagger" className="text-xs font-bold text-emerald-400 hover:underline">
              Mở Swagger API Docs &rarr;
            </a>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            <form onSubmit={handleGenerateToken} className="bg-slate-800/80 p-3.5 rounded-2xl border border-slate-700 flex flex-wrap sm:flex-nowrap gap-2 items-center">
              <input
                type="email"
                value={authEmail}
                onChange={(e) => setAuthEmail(e.target.value)}
                placeholder="Email tài khoản"
                className="flex-1 min-w-[140px] bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-xs text-white focus:outline-none focus:border-emerald-500"
                required
              />
              <input
                type="password"
                value={authPassword}
                onChange={(e) => setAuthPassword(e.target.value)}
                placeholder="Mật khẩu"
                className="w-32 bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-xs text-white focus:outline-none focus:border-emerald-500"
                required
              />
              <button type="submit" className="bg-emerald-600 hover:bg-emerald-500 text-white font-bold text-xs px-3.5 py-2 rounded-xl transition shrink-0">
                Lấy Token nhanh
              </button>
            </form>

            <form onSubmit={handleApplyToken} className="bg-slate-800/80 p-3.5 rounded-2xl border border-slate-700 flex gap-2 items-center">
              <input
                type="text"
                value={tokenInput}
                onChange={(e) => setTokenInput(e.target.value)}
                placeholder="Dán mã JWT Bearer Token của bạn vào đây..."
                className="flex-1 font-mono bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-xs text-emerald-300 focus:outline-none focus:border-emerald-500"
              />
              <button type="submit" className="bg-sky-600 hover:bg-sky-500 text-white font-bold text-xs px-3.5 py-2 rounded-xl transition shrink-0">
                Áp dụng
              </button>
              {token && (
                <button type="button" onClick={handleClearToken} className="bg-rose-600/80 hover:bg-rose-600 text-white font-bold text-xs px-3 py-2 rounded-xl transition shrink-0">
                  Xóa
                </button>
              )}
            </form>
          </div>

          {authMsg && <p className="text-xs text-emerald-300 font-semibold">{authMsg}</p>}
          {authError && <p className="text-xs text-rose-300 font-semibold">{authError}</p>}
        </section>

        {/* Filter Bar */}
        <section className="bg-white rounded-3xl p-6 shadow-sm border border-slate-100 space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div>
              <span className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-bold bg-emerald-50 text-emerald-700 border border-emerald-200">
                React 18 SPA + ASP.NET Core 9.0 Web API
              </span>
              <h1 className="text-2xl font-extrabold text-slate-900 mt-2">
                Khám phá Đội Xe Máy Điện Thông Minh EcoBike
              </h1>
            </div>

            <div className="flex flex-wrap gap-3">
              <input
                type="text"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Tìm xe (hoc sinh, VinFast, Quantum...)"
                className="px-4 py-2.5 rounded-xl border border-slate-200 text-sm focus:outline-none focus:border-emerald-500 w-64"
              />
              <select
                value={city}
                onChange={(e) => setCity(e.target.value)}
                className="px-4 py-2.5 rounded-xl border border-slate-200 text-sm focus:outline-none focus:border-emerald-500"
              >
                <option value="">Tất cả thành phố</option>
                <option value="TP. Hồ Chí Minh">TP. Hồ Chí Minh</option>
                <option value="Hà Nội">Hà Nội</option>
                <option value="Đà Nẵng">Đà Nẵng</option>
              </select>
            </div>
          </div>

          <div className="flex flex-wrap gap-2 pt-2 border-t border-slate-100">
            {CATEGORIES.map((cat) => (
              <button
                key={cat.id}
                onClick={() => setCategory(cat.id)}
                className={`px-4 py-2 rounded-xl text-xs font-bold transition flex items-center gap-2 ${
                  category === cat.id
                    ? 'bg-emerald-600 text-white shadow-sm'
                    : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                }`}
              >
                <span>{cat.label}</span>
                <span className="px-2 py-0.5 rounded-full text-[10px] bg-black/10">
                  {cat.badge}
                </span>
              </button>
            ))}
          </div>
        </section>

        {/* Vehicle Grid */}
        {!token ? (
          <div className="bg-amber-50 border border-amber-200 rounded-3xl p-10 text-center space-y-2">
            <h2 className="text-base font-extrabold text-amber-900">API đang khóa bảo mật bằng Bearer Token</h2>
            <p className="text-xs text-amber-800">
              Vui lòng bấm <strong>"Lấy Token nhanh"</strong> hoặc dán JWT Token của bạn ở thanh phía trên để tải dữ liệu từ <code>/api/vehicles</code>.
            </p>
          </div>
        ) : loading ? (
          <div className="text-center py-16 text-slate-500 font-semibold">
            Đang tải dữ liệu từ ASP.NET Core 9.0 Web API (/api/vehicles)...
          </div>
        ) : (
          <section className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
            {vehicles.map((v) => (
              <VehicleCard
                key={v.id}
                vehicle={v}
                onSelect={() => setSelectedVehicle(v)}
              />
            ))}
          </section>
        )}
      </main>

      {selectedVehicle && (
        <BookingModal
          vehicle={selectedVehicle}
          coupons={coupons}
          onCalculate={calculateBookingQuote}
          onClose={() => setSelectedVehicle(null)}
        />
      )}
    </div>
  );
}
