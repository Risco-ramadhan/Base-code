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
          primary: '#8C57FF',
          'on-primary': '#FFFFFF',
          secondary: '#8A8D93',
          'on-secondary': '#FFFFFF',
          success: '#56CA00',
          'on-success': '#FFFFFF',
          info: '#16B1FF',
          'on-info': '#FFFFFF',
          warning: '#FFB400',
          'on-warning': '#FFFFFF',
          error: '#FF4C51',
          'on-error': '#FFFFFF',
          background: '#F4F5FA',
          'on-background': '#2E263D',
          surface: '#FFFFFF',
          'on-surface': '#2E263D',
        },
        variables: {
          'border-color': '#2E263D',
          'border-opacity': 0.12,
          'high-emphasis-opacity': 0.9,
          'medium-emphasis-opacity': 0.7,
        },
      },
      dark: {
        dark: true,
        colors: {
          primary: '#8C57FF',
          'on-primary': '#FFFFFF',
          secondary: '#8A8D93',
          'on-secondary': '#FFFFFF',
          success: '#56CA00',
          'on-success': '#FFFFFF',
          info: '#16B1FF',
          'on-info': '#FFFFFF',
          warning: '#FFB400',
          'on-warning': '#FFFFFF',
          error: '#FF4C51',
          'on-error': '#FFFFFF',
          background: '#28243D',
          'on-background': '#E7E3FC',
          surface: '#312D4B',
          'on-surface': '#E7E3FC',
        },
        variables: {
          'border-color': '#E7E3FC',
          'border-opacity': 0.12,
          'high-emphasis-opacity': 0.9,
          'medium-emphasis-opacity': 0.7,
        },
      },
    },
  },
  defaults: {
    VCard: {
      rounded: 'lg',
      elevation: 0,
    },
    VBtn: {
      rounded: 'md',
      fontWeight: 500,
    },
    VTextField: {
      variant: 'outlined',
      density: 'comfortable',
      color: 'primary',
    },
    VSelect: {
      variant: 'outlined',
      density: 'comfortable',
      color: 'primary',
    },
    VTextarea: {
      variant: 'outlined',
      density: 'comfortable',
      color: 'primary',
    },
    VChip: {
      rounded: 'pill',
    },
  },
})
