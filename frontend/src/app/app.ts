import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';

import { ColdStartService } from './core/http/cold-start.interceptor';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly coldStart = inject(ColdStartService);
}
