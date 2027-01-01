import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  resolve: {
    dedupe: ['react', 'react-dom', '@emotion/react', '@emotion/styled', '@mui/material'],
  },
  server: {
    proxy: {
      '/api': 'http://localhost:5049',
      '/uploads': 'http://localhost:5049',
      '/hubs': { target: 'http://localhost:5049', ws: true },
    },
  },
})
