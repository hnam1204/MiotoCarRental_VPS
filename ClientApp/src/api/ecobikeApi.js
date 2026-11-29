/**
 * Tầng gọi RESTful API từ ReactJS sang Backend ASP.NET Core 9.0 Web API
 * Đường dẫn gốc: /api (Bảo vệ bằng JWT Bearer Token)
 */

const API_BASE = '/api';
export const TOKEN_STORAGE_KEY = 'ecobike_api_token';

export function getStoredToken() {
  try {
    return (localStorage.getItem(TOKEN_STORAGE_KEY) || '').trim();
  } catch {
    return '';
  }
}

export function setStoredToken(token) {
  try {
    const clean = (token || '').replace(/^Bearer\s+/i, '').trim();
    if (clean) {
      localStorage.setItem(TOKEN_STORAGE_KEY, clean);
    } else {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  } catch {
    // ignore storage errors
  }
}

function buildAuthHeaders(extra = {}) {
  const token = getStoredToken();
  const headers = { ...extra };
  if (token) {
    headers['Authorization'] = `Bearer ${token}`;
  }
  return headers;
}

async function handleJsonResponse(response, fallbackMsg) {
  if (response.status === 401) {
    const err = new Error('Vui lòng nhập hoặc khởi tạo Bearer Token để truy cập REST API.');
    err.code = 'UNAUTHORIZED';
    throw err;
  }
  if (!response.ok) {
    throw new Error(fallbackMsg);
  }
  return response.json();
}

export async function requestApiToken(email, password) {
  const response = await fetch(`${API_BASE}/auth/token`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password })
  });
  const data = await response.json();
  if (!response.ok || !data.accessToken) {
    throw new Error(data.message || 'Tài khoản hoặc mật khẩu không chính xác.');
  }
  setStoredToken(data.accessToken);
  return data;
}

export async function fetchVehicles(filters = {}) {
  const params = new URLSearchParams();
  if (filters.category !== undefined && filters.category !== '') params.append('category', filters.category);
  if (filters.city) params.append('city', filters.city);
  if (filters.brand) params.append('brand', filters.brand);
  if (filters.requiresLicense !== undefined && filters.requiresLicense !== '') {
    params.append('requiresLicense', filters.requiresLicense);
  }
  if (filters.maxPrice) params.append('maxPrice', filters.maxPrice);
  if (filters.search) params.append('search', filters.search);

  const response = await fetch(`${API_BASE}/vehicles?${params.toString()}`, {
    headers: buildAuthHeaders()
  });
  return handleJsonResponse(response, 'Không thể tải danh sách xe máy điện từ .NET Core API');
}

export async function fetchVehicleById(id) {
  const response = await fetch(`${API_BASE}/vehicles/${id}`, {
    headers: buildAuthHeaders()
  });
  return handleJsonResponse(response, 'Không tìm thấy thông tin xe');
}

export async function fetchSystemStats() {
  const response = await fetch(`${API_BASE}/stats`, {
    headers: buildAuthHeaders()
  });
  return handleJsonResponse(response, 'Không thể tải thống kê hệ thống');
}

export async function fetchCoupons() {
  const response = await fetch(`${API_BASE}/coupons`, {
    headers: buildAuthHeaders()
  });
  return handleJsonResponse(response, 'Không thể tải danh sách mã giảm giá');
}

export async function fetchStations() {
  const response = await fetch(`${API_BASE}/stations`, {
    headers: buildAuthHeaders()
  });
  return handleJsonResponse(response, 'Không thể tải danh sách trạm sạc');
}

export async function calculateBookingQuote(vehicleId, days, couponCode = '') {
  const params = new URLSearchParams({
    vehicleId: String(vehicleId),
    days: String(days),
    couponCode: couponCode || ''
  });
  const response = await fetch(`${API_BASE}/bookings/calculate?${params.toString()}`, {
    method: 'POST',
    headers: buildAuthHeaders()
  });
  return handleJsonResponse(response, 'Không thể tính phí thuê xe');
}
