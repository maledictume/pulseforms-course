import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
export default defineConfig({ plugins: [react()], server: { port: 5173, proxy: { '/api': 'http://localhost:5080', '/openapi': 'http://localhost:5080', '/realtime': { target: 'http://localhost:5082', ws: true } } } });
