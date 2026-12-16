import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';

bootstrapApplication(App, appConfig)
  .catch((err) => {
    console.error('Failed to start Dex.', err);
    const root = document.querySelector('app-root');
    if (root) {
      const message = document.createElement('p');
      message.className = 'flex min-h-screen items-center justify-center p-4 text-center';
      message.textContent = 'Unable to load the application. Please refresh the page and try again.';
      message.setAttribute('role', 'alert');
      root.replaceChildren(message);
    }
  });
