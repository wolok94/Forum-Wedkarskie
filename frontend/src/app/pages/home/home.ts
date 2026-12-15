import { Component } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

interface Post {
  id: number;
  title: string;
  excerpt: string;
  author: string;
  category: string;
  date: string;
  comments: number;
  rating: number;
}

@Component({
  selector: 'app-home',
  imports: [RouterLink],
  templateUrl: './home.html',
  styleUrl: './home.css',
})
export class Home {
  constructor(private router: Router) {}

  get isModerator(): boolean {
    const role = localStorage.getItem('role');
    return role === 'moderator' || role === 'admin';
  }

  get isLoggedIn(): boolean {
    return !!localStorage.getItem('accessToken');
  }

  logout() {
    localStorage.removeItem('accessToken');
    localStorage.removeItem('role');
    localStorage.removeItem('username');
    this.router.navigateByUrl('/login');
  }

  categories = [
    'Wszystkie',
    'Porady',
    'Rozpoznawanie ryb',
    'Sprzęt',
    'Techniki połowu',
    'Dyskusje'
  ];

  posts: Post[] = [
    {
      id: 1,
      title: 'Jaki zestaw na szczupaka jesienią?',
      excerpt: 'Szukam porady w sprawie przynęt i wędziska na zimne wody.',
      author: 'Marek',
      category: 'Porady',
      date: '2026-11-28',
      comments: 12,
      rating: 18
    },
    {
      id: 2,
      title: 'Co to za ryba?',
      excerpt: 'Złowiłem dziś taką rybę w małej rzece. Pomożecie ją rozpoznać?',
      author: 'Ania',
      category: 'Rozpoznawanie ryb',
      date: '2026-11-27',
      comments: 5,
      rating: 9
    },
    {
      id: 3,
      title: 'Wędka spinningowa do 300 zł',
      excerpt: 'Polecacie coś sensownego na początek?',
      author: 'Tomek',
      category: 'Sprzęt',
      date: '2026-11-25',
      comments: 20,
      rating: 14
    },
    {
      id: 4,
      title: 'Jak łowić metodą method feeder?',
      excerpt: 'Opisuję swoje doświadczenia z zestawem i zanętą na karpie.',
      author: 'Kasia',
      category: 'Techniki połowu',
      date: '2026-11-22',
      comments: 8,
      rating: 11
    }
  ];
}