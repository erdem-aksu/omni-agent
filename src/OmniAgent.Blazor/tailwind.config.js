/** @type {import('tailwindcss').Config} */
const mudColor = (variable) => `color-mix(in srgb, var(${variable}) calc(<alpha-value> * 100%), transparent)`;

module.exports = {
    darkMode: 'class',
    content: [
        "./Components/**/*.razor",
        "./Resources/js/*.js"
    ],
    prefix: "",
    theme: {
        screens: {
            'xs': '576px',
            'sm': '768px',
            'md': '1024px',
            'lg': '1280px',
            'xl': '1920px',
            '2xl': '2560px',
        },
        container: {
            center: true,
            padding: "2rem",
            screens: {
                "2xl": "1400px",
            },
        },
        extend: {
            fontSize: {
                'lg': ['1.125rem', 'normal'], // 18px
                'xl': ['1.25rem', 'normal'], // 20px
                '2xl': ['1.5rem', 'normal'], // 24px
                '3xl': ['1.875rem', 'normal'], // 30px
                '4xl': ['2.25rem', 'normal'], // 36px
            },
            colors: {
                primary: {
                    DEFAULT: mudColor('--mud-palette-primary'),
                    light: mudColor('--mud-palette-primary-lighten'),
                    dark: mudColor('--mud-palette-primary-darken'),
                    darker: mudColor('--mud-palette-primary-darken'),
                    on: {
                        DEFAULT: "#ffffff",
                        light: "#ffffff",
                        dark: "#ffffff",
                        darker: "#ffffff",
                    },
                },
                secondary: mudColor('--mud-palette-secondary'),
                info: {
                    DEFAULT: mudColor('--mud-palette-info'),
                    on: "#ffffff",
                },
                success: {
                    DEFAULT: mudColor('--mud-palette-success'),
                    on: "#ffffff",
                },
                warning: {
                    DEFAULT: mudColor('--mud-palette-warning'),
                    on: "#ffffff",
                },
                danger: {
                    DEFAULT: mudColor('--mud-palette-error'),
                    on: "#ffffff",
                },
                card: {
                    DEFAULT: mudColor('--mud-palette-surface'),
                    flat: mudColor('--mud-palette-background-gray'),
                    foreground: mudColor('--mud-palette-text-primary'),
                },
                muted: {
                    DEFAULT: mudColor('--mud-palette-text-disabled'),
                    foreground: mudColor('--mud-palette-text-secondary'),
                },
                foreground: mudColor('--mud-palette-text-primary'),
            },
            lineHeight: {
                'normal': 'normal',
            }
        },
    },
    plugins: [],
}