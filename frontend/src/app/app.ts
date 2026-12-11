import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, TranslocoPipe],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  private readonly transloco = inject(TranslocoService);

  protected changeLanguage(language: 'es' | 'en'): void {
    this.transloco.setActiveLang(language);
  }
}
