import { defineConfig } from 'astro/config';

export default defineConfig({
  base: process.env.AEROCRM_CONNECTED === '1' ? '/crm' : '/',
  devToolbar: { enabled: false },
});
