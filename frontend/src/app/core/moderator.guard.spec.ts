import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree } from '@angular/router';
import { routes } from '../app.routes';
import { setupTestBed, signIn } from '../testing/test-helpers';
import { moderatorGuard } from './moderator.guard';

describe('moderatorGuard', () => {
  beforeEach(setupTestBed);

  const check = () =>
    TestBed.runInInjectionContext(() =>
      moderatorGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );

  it.each(['moderator', 'admin'])('wpuszcza rolę %s', (role) => {
    signIn(role);
    expect(check()).toBe(true);
  });

  it('gościa i zwykłego użytkownika odsyła na stronę główną', () => {
    expect((check() as UrlTree).toString()).toBe('/');

    signIn('user');
    expect((check() as UrlTree).toString()).toBe('/');
  });

  it.each(['moderator', 'reports'])('chroni trasę /%s', (path) => {
    expect(routes.find((r) => r.path === path)?.canActivate).toContain(moderatorGuard);
  });

  it('trasa post/create jest przed post/:id – inaczej "create" byłoby traktowane jak id', () => {
    const paths = routes.map((r) => r.path);
    expect(paths.indexOf('post/create')).toBeLessThan(paths.indexOf('post/:id'));
  });
});
