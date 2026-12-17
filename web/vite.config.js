import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// In development, /api requests go to the ASP.NET Core API.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': process.env.API_URL || 'http://localhost:5015',
    },
  },
});
