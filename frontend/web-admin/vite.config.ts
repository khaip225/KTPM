import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import path from 'path';
import { defineConfig, loadEnv } from 'vite';

export default defineConfig(({ mode }) => {
  // Biến không có tiền tố VITE_ chỉ dùng ở dev server, KHÔNG bị đóng gói vào bundle phía client.
  const env = loadEnv(mode, process.cwd(), '');
  const apiTarget = env.API_PROXY_TARGET || 'https://localhost:7001';

  return {
    plugins: [react(), tailwindcss()],
    resolve: {
      alias: {
        '@': path.resolve(__dirname, '.'),
      },
    },
    server: {
      host: '0.0.0.0',
      port: 3000,
      strictPort: true,
      // Dev: FE gọi đường dẫn tương đối /api, /hubs, /uploads → Vite chuyển tiếp sang ASP.NET Core (không cần CORS).
      proxy: {
        '/api': { target: apiTarget, changeOrigin: true, secure: false },
        '/hubs': { target: apiTarget, changeOrigin: true, secure: false, ws: true },
        '/uploads': { target: apiTarget, changeOrigin: true, secure: false },
      },
    },
  };
});
