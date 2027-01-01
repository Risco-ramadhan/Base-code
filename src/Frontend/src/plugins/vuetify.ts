import '@mdi/font/css/materialdesignicons.css'
import 'vuetify/styles'
import { createVuetify } from 'vuetify'

export const vuetify = createVuetify({
  theme: {
    defaultTheme: 'light',
    themes: {
      light: {
        dark: false,
        colors: {
          primary: '#1E3A5F',
          'on-primary': '#FFFFFF',
          secondary: '#52525B',
          'on-secondary': '#FFFFFF',
          success: '#15803D',
          'on-success': '#FFFFFF',
          info: '#0369A1',
          'on-info': '#FFFFFF',
          warning: '#B45309',
          'on-warning': '#FFFFFF',
          error: '#B91C1C',
          'on-error': '#FFFFFF',
          background: '#F7F7F8',
          'on-background': '#18181B',
          surface: '#FFFFFF',
          'on-surface': '#18181B',
        },
        variables: {
          'border-color': '#18181B',
          'border-opacity': 0.1,
          'high-emphasis-opacity': 0.92,
          'medium-emphasis-opacity': 0.64,
        },
      },
      dark: {
        dark: true,
        colors: {
          primary: '#60A5FA',
          'on-primary': '#0E1014',
          secondary: '#9CA3AF',
          'on-secondary': '#0E1014',
          success: '#4ADE80',
          'on-success': '#052E16',
          info: '#38BDF8',
          'on-info': '#082F49',
          warning: '#FBBF24',
          'on-warning': '#451A03',
          error: '#F87171',
          'on-error': '#450A0A',
          background: '#0E1014',
          'on-background': '#F4F4F5',
          surface: '#151820',
          'on-surface': '#F4F4F5',
        },
        variables: {
          'border-color': '#F4F4F5',
          'border-opacity': 0.1,
          'high-emphasis-opacity': 0.92,
          'medium-emphasis-opacity': 0.64,
        },
      },
    },
  },
  defaults: {
    VCard: {
      rounded: 'md',
      elevation: 0,
    },
    VBtn: {
      rounded: 'md',
      elevation: 0,
      fontWeight: 500,
    },
    VTextField: {
      variant: 'outlined',
      density: 'compact',
      color: 'primary',
    },
    VSelect: {
      variant: 'outlined',
      density: 'compact',
      color: 'primary',
    },
    VTextarea: {
      variant: 'outlined',
      density: 'compact',
      color: 'primary',
    },
    VChip: {
      rounded: 'sm',
    },
    VDataTableServer: {
      density: 'comfortable',
    },
    VAlert: {
      rounded: 'md',
    },
  },
})
