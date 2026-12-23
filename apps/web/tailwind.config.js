/** @type {import('tailwindcss').Config} */
export default {
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      fontFamily: {
        sans: ['Inter', 'ui-sans-serif', 'system-ui', '-apple-system', 'Segoe UI', 'Roboto', 'sans-serif'],
      },
      colors: {
        canvas: '#FAFAF9',
        surface: '#FFFFFF',
        ink: {
          DEFAULT: '#1C1917',
          secondary: '#57534E',
          muted: '#78716C',
        },
        line: '#E7E5E4',
        brand: {
          DEFAULT: '#0F766E',
          hover: '#115E59',
          accent: '#0D9488',
          soft: '#F0FDFA',
          border: '#99F6E4',
        },
      },
    },
  },
  plugins: [],
};
