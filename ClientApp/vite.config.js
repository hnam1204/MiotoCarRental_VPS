import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Cấu hình Vite cho ReactJS Frontend phục vụ tại đường dẫn /react trên ASP.NET Core 9.0 & VPS
export default defineConfig({
  base: '/react/',
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5287',
        changeOrigin: true,
        secure: false
      }
    }
  },
  build: {
    outDir: '../wwwroot/react',
    emptyOutDir: true
  }
});
