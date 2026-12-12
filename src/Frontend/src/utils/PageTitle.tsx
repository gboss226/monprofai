import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'

const APP = 'MonProfIA'

/** The name of each page in the browser tab, by path (first match wins). */
const TITLES: [RegExp, string][] = [
  [/^\/$/, 'Ton prof particulier IA'],
  [/^\/login/, 'Connexion'],
  [/^\/register/, 'Inscription'],
  [/^\/onboarding/, 'Bienvenue'],
  [/^\/matiere/, 'Choisir une matière'],
  [/^\/dashboard/, 'Accueil'],
  [/^\/programme\/[^/]+/, 'Chapitre'],
  [/^\/programme/, 'Programme'],
  [/^\/reviser/, 'Réviser'],
  [/^\/flashcards/, 'Flashcards'],
  [/^\/seances/, 'Mes séances'],
  [/^\/planning/, 'Mon planning'],
  [/^\/plan/, 'Plan d’étude'],
  [/^\/diagnostic/, 'Diagnostic'],
  [/^\/cours/, 'Cours avec Paul'],
  [/^\/tutor/, 'Question à Paul'],
  [/^\/exercises/, 'Exercice'],
  [/^\/carte/, 'Carte des notions'],
  [/^\/photo/, 'Photo'],
  [/^\/parametres/, 'Paramètres'],
  [/^\/parent\/ajouter/, 'Ajouter un enfant'],
  [/^\/parent\/[^/]+\/programme/, 'Programme · Suivi'],
  [/^\/parent\/[^/]+\/seances/, 'Séances · Suivi'],
  [/^\/parent\/[^/]+/, 'Suivi'],
  [/^\/parent/, 'Espace parent'],
  [/^\/admin\/comptes\/[^/]+/, 'Compte · Admin'],
  [/^\/admin\/comptes/, 'Comptes · Admin'],
  [/^\/admin\/journal/, 'Journal · Admin'],
  [/^\/admin/, 'Statistiques'],
]

/** « Réviser · MonProfIA » in the browser tab, following the page. */
export function PageTitle() {
  const { pathname } = useLocation()
  useEffect(() => {
    const title = TITLES.find(([pattern]) => pattern.test(pathname))?.[1]
    document.title = title ? `${title} · ${APP}` : APP
  }, [pathname])
  return null
}
