/** @type {import('tailwindcss').Config} */

module.exports = {
  darkMode: 'class',
  content: ["./src/**/*.{html,ts,css,scss,sass,less,styl}"],
  theme: {
    screens: {
      'xs': '480px',
      'sm': '640px',
      'md': '768px',
      'lg': '1024px',
      'xl': '1280px',
      '2xl': '1536px',
    },
    extend: {
      colors: {
        canvas: '#EDF1F5',
        surface: '#FFFFFF',
        rail: '#0B1220',
        /* Completely refreshed Executive Teal-Emerald brand palette */
        brand: {
          25: '#F2FCFB',
          50: '#F0FDFA',
          100: '#CCFBF1',
          200: '#99F6E4',
          300: '#5EEAD4',
          400: '#2DD4BF',
          500: '#14B8A6',
          600: '#0D9488',
          700: '#0F766E',
          800: '#115E59',
          900: '#134E4A',
          950: '#042F2E',
        },
        'gray-dark': '#0F172A',
      },
      fontFamily: {
        sans: ['"Inter"', '"Plus Jakarta Sans"', 'system-ui', '-apple-system', 'sans-serif'],
        outfit: ['"Space Grotesk"', '"Plus Jakarta Sans"', 'system-ui', 'sans-serif'],
        display: ['"Space Grotesk"', '"Plus Jakarta Sans"', 'system-ui', 'sans-serif'],
      },
      fontSize: {
        'theme-xs': ['12px', { lineHeight: '18px' }],
        'theme-sm': ['13.5px', { lineHeight: '20px' }],
        'theme-xl': ['20px', { lineHeight: '28px' }],
        'title-sm': ['24px', { lineHeight: '32px' }],
        'title-md': ['30px', { lineHeight: '38px' }],
      },
      boxShadow: {
        'theme-xs': '0 1px 2px 0 rgba(11, 18, 32, 0.04)',
        'theme-sm': '0 2px 6px -1px rgba(11, 18, 32, 0.06), 0 1px 2px -1px rgba(11, 18, 32, 0.04)',
        'theme-md': '0 10px 26px -8px rgba(11, 18, 32, 0.11), 0 3px 8px -3px rgba(11, 18, 32, 0.05)',
        'theme-lg': '0 18px 40px -12px rgba(11, 18, 32, 0.18), 0 6px 14px -6px rgba(11, 18, 32, 0.08)',
        'card': '0 1px 2px rgba(11, 18, 32, 0.04), 0 0 0 1px rgba(203, 213, 225, 0.55)',
        'card-hover': '0 12px 28px -10px rgba(11, 18, 32, 0.12), 0 0 0 1px rgba(45, 212, 191, 0.55)',
        'btn-primary': '0 2px 4px rgba(13, 148, 136, 0.28), 0 8px 18px -4px rgba(13, 148, 136, 0.30)',
      },
      borderRadius: {
        'card': '18px',
      },
      zIndex: {
        1: '1',
        9: '9',
        99: '99',
        999: '999',
        9999: '9999',
        99999: '99999',
        999999: '999999',
      },
    },
  },
  plugins: [],
};
