import { Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ThemeService } from './core/services/theme.service';

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  protected readonly title = signal('SplitGuru');
  // Eagerly initialize theme on root mount so login/register/app all reflect saved/system theme
  protected readonly themeService = inject(ThemeService);
}
