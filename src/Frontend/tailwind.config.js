/** @type {import('tailwindcss').Config} */
export default {
  content: [
    "./index.html",
    "./src/**/*.{js,ts,jsx,tsx}",
  ],
  theme: {
    extend: {
      colors: {
        // The night blue of the logo: brand panel, wordmark, avatar.
        brand: {
          DEFAULT: '#14285a',
          light: '#1e3a8a',
        },
      },
      fontFamily: {
        // Titles: round and bold, close to the logo. Served from the npm package, no third-party CDN.
        display: ['"Plus Jakarta Sans Variable"', '"Plus Jakarta Sans"', 'ui-sans-serif', 'system-ui', 'sans-serif'],
      },
      // The text sizes of the site, next to Tailwind's xs (12), sm (14), base (16), lg (18), xl (20), 2xl (24) and 3xl (30).
      // Font size only: the line height stays the one of the element, as with the old text-[13px].
      fontSize: {
        '3xs': '9px',
        '2xs': '11px',
        note: '13px',
        body: '15px',
        lead: '17px',
        title: '22px',
        display: '28px',
      },
    },
  },
  plugins: [],
}
