# Screenplay authoring card

## Method

1. Name the actor, the request and the visible outcome. Put the decision in a command.
2. Record each accepted decision as a past-tense event owned by one history.
3. Work backward from the caller: a read model with a key, a projection, a query, a screen whose actions issue the commands.
4. Specify an acceptance, a refusal and the resulting view, with deterministic IDs.
5. Validate, run the specifications, then run on Stage only when asked.

## Example

Save as `rooms.play` in a folder that holds only this model.

```screenplay
domain Example.Training
command reads protected

concept RoomId : Uuid
concept RoomName : String
  validate
    not empty message "Enter a room name"

module Training
  feature Rooms
    slice StateChange RegisterRoom
      command RegisterRoom
        id RoomId generated identifier
        name RoomName
        produces RoomRegistered
          for id
          name = name
        returns id
      event RoomRegistered
        name RoomName
      specification RegistersARoom
        when RegisterRoom
          for "11111111-1111-4111-8111-111111111111"
          name = "Cedar"
        then RoomRegistered
          for "11111111-1111-4111-8111-111111111111"
          name = "Cedar"
        then returns "11111111-1111-4111-8111-111111111111"
      specification RefusesABlankName
        when RegisterRoom
          for "11111111-1111-4111-8111-111111111111"
          name = ""
        then error "Enter a room name"

    slice StateChange RetireRoom
      command RetireRoom
        id RoomId identifier
        reads Room
        produces RoomRetired
          for id
      event RoomRetired

    slice StateView RoomList
      readmodel Room
        id RoomId key
        name RoomName
      projection RoomProjection => Room
        from RoomRegistered
          id = $eventSourceId
        remove with RoomRetired
      query AllRooms => observable Room[]
      query RoomById => Room optional
        by id RoomId
      screen Rooms
        title "Training rooms"
        data Room[] via query AllRooms
        action RegisterRoom for screen
          label "Register room"
        action RetireRoom for item
          label "Retire room"
          with id from item.id
        table Room
          column name label "Room"
      specification ShowsARegisteredRoom
        given RoomRegistered
          for "11111111-1111-4111-8111-111111111111"
          name = "Cedar"
        then query RoomById
          arguments
            id = "11111111-1111-4111-8111-111111111111"
          result
            id = "11111111-1111-4111-8111-111111111111"
            name = "Cedar"
```

## Loop

```bash
cratis screenplay validate rooms.play --executable --target cratis --name App --warnaserror -o plain --min-severity warning
cratis specs rooms.play
cratis run rooms.play --detach -o json
cratis stop <container>
```

Require 0 errors and warnings, every specification passed, none unsupported, and target admission passed. Before publishing a render, `cratis render rooms.play --name App --check --summary --min-severity warning` is an optional concise check; use explicit `-o json` for machine parsing. Screens are not run by specifications. Run needs Docker and an explicit request. To start a record, `cratis screenplay scaffold records Room name:String` writes the standard slices; add the business rules afterwards.

## Traps

`PLAY0008`: the Boolean primitive is `Bool`.

```screenplay expect PLAY0008
concept Active : Boolean
```

`PLAY0523`: an example never assigns a generated ID; supply it with `for`.

```screenplay expect PLAY0523
concept RoomId : Uuid
module M
  feature F
    slice StateChange S
      command Register
        id RoomId generated identifier
        produces Registered
          for id
      event Registered
      example E : Register
        id = "11111111-1111-4111-8111-111111111111"
```

`PLAY0533`: a command needs a UI issuer, such as a screen action.

```screenplay expect PLAY0533
concept RoomId : Uuid
module Training
  feature Rooms
    slice StateChange RetireRoom
      command RetireRoom
        id RoomId identifier
        produces RoomRetired
          for id
      event RoomRetired
```

## Target limits

Admission refuses what Stage cannot run, with `STAGE-ESM-*` codes. Count with `increment` or `decrement`, not `add by 1`. A reaction cannot read a view and produce a fact; invoke a command that reads the state. Joins, reducers and scoped constraints need code. Matrix: https://www.cratis.io/stage/reference/esm-feature-matrix

## Go deeper

Install the `cratis/modeling/screenplay-stage` profile with `cratis ai`. Grammar pages: https://www.cratis.io/screenplay/
