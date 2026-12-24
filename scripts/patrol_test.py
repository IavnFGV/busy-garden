"""The round tells only what is new, remembers the rest and does not trust the model blindly. Without a network."""
import json, pathlib, sys, tempfile, unittest
from unittest import mock

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import patrol

FAMILY = [{'name': 'Мак', 'repo': 'some/poppy', 'task': 7}, {'name': 'Лён', 'repo': 'some/flax'}]


def seen(broken=None, found=None, **more):
    return {'commit': 'abc', 'broken': broken or {}, 'excused': {}, 'strange': [], 'read': None if found is None else {'key': 'abc 1', 'found': found}} | more


def one(rule, where='a.cs:1', verdict='broken', why='Так нельзя'): return {'rule': rule, 'verdict': verdict, 'where': where, 'why': why}


@mock.patch.object(patrol, 'FAMILY', FAMILY)
class Patrol(unittest.TestCase):
    def test_moved_line_is_not_news_but_another_file_is(self):
        old = {'look-names': 'числом: a.cs:1, b.cs:2'}
        self.assertEqual(patrol.fresh(old, {'look-names': 'числом: a.cs:9'}), {})
        self.assertIn('look-names', patrol.fresh(old, {'look-names': 'числом: a.cs:1, c.cs:3'}))
        self.assertIn('net-told', patrol.fresh(old, old | {'net-told': 'нет'}))
        self.assertEqual(patrol.fresh({'garden-version': 'v0.4.0'}, {'garden-version': 'v0.5.0'}), {})

    def test_other_words_of_the_model_are_not_news(self):
        old = {'found': [one('net-told'), one('other', 'a.cs:1')]}
        self.assertEqual(patrol.noticed(old, {'found': [one('net-told', 'b.cs:5', why='Иначе'), one('other', 'a.cs:9')]}), [])
        self.assertEqual(len(patrol.noticed(old, {'found': [one('idle-cpu'), one('other', 'b.cs:1'), one('look-names', verdict='script-wrong')]})), 2)

    def test_page_remembers_its_state(self):
        body = patrol.page({'some/poppy': seen({'look-names': 'a -- b --> c'}, [one('net-told', why='@all | <b>')], unread='нет лимита'), 'some/flax': {'failed': 'нет сети'}}, '24.12.2026', 'v1')
        self.assertEqual(list(patrol.remembered(body)), ['some/poppy'])
        self.assertEqual(patrol.remembered(body)['some/poppy']['read']['key'], 'abc 1')
        for words in ('some/poppy#7', 'Не удалось проверить', 'нет лимита'): self.assertIn(words, body)
        self.assertNotIn('@all', body.split('<!-- state')[0])
        self.assertEqual(patrol.remembered('чужой текст'), {})

    def test_first_look_is_silent(self):
        now = {'some/poppy': seen({'net-told': 'нет'}, [one('idle-cpu')]), 'some/flax': seen({'net-told': 'нет'})}
        self.assertEqual(patrol.news({}, now), '')
        told = patrol.news({'some/poppy': seen(), 'some/flax': now['some/flax']}, now)
        self.assertIn('some/poppy#7', told)
        self.assertNotIn('idle-cpu', told)  # Copilot has read it for the first time.
        self.assertNotIn('some/flax', told)
        self.assertIn('idle-cpu', patrol.news({'some/poppy': seen(now['some/poppy']['broken'], [])}, now))

    def test_invented_places_and_rules_are_dropped(self):
        with tempfile.TemporaryDirectory() as folder:
            pathlib.Path(folder, 'a.cs').write_text('1\n2\n', 'utf-8')
            said = [one('net-told', 'a.cs:2'), one('net-told', 'a.cs:3'), one('net-told', 'no.cs:1'), one('no-rule'), one('net-told', '../x'), one('net-told', verdict='fine')]
            self.assertEqual(patrol.judged('Вот.\n```json\n' + json.dumps(said) + '\n```', folder), said[:1])
            with self.assertRaises(ValueError): patrol.judged('Не знаю', folder)

    def test_model_is_told_what_was_declined(self):
        rows = [('net-told', patrol.conform.NO, 'нет', 'Сказано')]
        said = patrol.task('.', rows, [], [one('feedback-journal', 'b.cs', why='Там готовые фразы')])
        self.assertIn('- feedback-journal, b.cs: Там готовые фразы', said)
        for program in json.loads((patrol.conform.GARDEN / 'docs/family.json').read_text('utf-8')):
            for no in program.get('declined', []):
                self.assertIn(no['rule'], {name for name, *_ in patrol.conform.rules()})
                self.assertTrue(no['where'] and no['why'])

    def test_same_code_is_not_read_twice_and_a_refusal_keeps_the_old(self):
        with tempfile.TemporaryDirectory() as folder:
            reader = mock.Mock(return_value=[one('net-told')])
            first = patrol.look(folder, {}, reader)
            self.assertEqual(patrol.look(folder, first, reader)['read'], first['read'])
            self.assertEqual(reader.call_count, 1)
            again = patrol.look(folder, {'read': {'key': 'old', 'found': [one('idle-cpu')]}}, mock.Mock(side_effect=RuntimeError('лимит')))
            self.assertEqual(again['read']['key'], 'old')
            self.assertIn('лимит', again['unread'])


if __name__ == '__main__': unittest.main()
